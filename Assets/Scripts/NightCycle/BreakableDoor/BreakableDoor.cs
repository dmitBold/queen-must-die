using UnityEngine;
using Zenject;

namespace NightCycle
{
    /// <summary>
    /// Дверь, которая разлетается на куски от удара снаружи. Куски проходят сквозь Бет, падают и остаются лежать.
    /// После загрузки сохранения обломки ставятся статичной кучей в заранее записанные позы.
    /// </summary>
    public class BreakableDoor : MonoBehaviour
    {
        private const float SplinterMassLimit = 0.5f;

        /// <summary>Цельный коллайдер закрытой двери. При сломе выключается.</summary>
        [SerializeField] private Collider _solid;
        /// <summary>Все куски двери: кинематические, коллайдеры выключены до слома.</summary>
        [SerializeField] private Rigidbody[] _pieces;
        /// <summary>Облако пыли в момент слома. Необязательно.</summary>
        [SerializeField] private ParticleSystem _breakDust;

        /// <summary>Куда летят куски, в локальных осях двери: внутрь дома.</summary>
        [Header("Слом")]
        [SerializeField] private Vector3 _pushDirection = Vector3.back;
        /// <summary>Скорость крупных кусков вдоль направления удара, м/с.</summary>
        [SerializeField] private float _push = 4f;
        /// <summary>Случайный разброс скорости кусков, м/с.</summary>
        [SerializeField] private float _spread = 1.5f;
        /// <summary>Подброс кусков вверх, м/с.</summary>
        [SerializeField] private float _lift = 1f;
        /// <summary>Закрутка крупных кусков, рад/с.</summary>
        [SerializeField] private float _spin = 3f;
        /// <summary>Закрутка щепок, рад/с. Щепки — куски легче SplinterMassLimit.</summary>
        [SerializeField] private float _splinterSpin = 20f;

        /// <summary>Позы кусков в куче обломков после загрузки, в локальных осях двери. Индексы совпадают с кусками.</summary>
        [Header("Обломки после загрузки")]
        [SerializeField] private Vector3[] _restPositions;
        [SerializeField] private Quaternion[] _restRotations;

        private CharacterController _playerController;
        private bool _broken;

        [Inject]
        private void Construct(FirstPersonController player)
        {
            _playerController = player.GetComponent<CharacterController>();
        }

        /// <summary>Разносит дверь: куски становятся физическими и летят внутрь дома. Повторный вызов ничего не делает.</summary>
        public void Break()
        {
            if (!TryBeginBreak()) return;
            if (_breakDust != null) _breakDust.Play();

            foreach (Rigidbody piece in _pieces)
            {
                foreach (Collider pieceCollider in piece.GetComponents<Collider>())
                {
                    pieceCollider.enabled = true;
                    // Обломки летят в Бет и лежат у неё под ногами: она не должна спотыкаться и вставать на них.
                    if (_playerController != null) Physics.IgnoreCollision(pieceCollider, _playerController);
                }
            }
            IgnoreCollisionsBetweenPieces();

            Vector3 direction = transform.TransformDirection(_pushDirection).normalized;
            foreach (Rigidbody piece in _pieces)
            {
                bool splinter = piece.mass < SplinterMassLimit;
                piece.isKinematic = false;
                Vector3 velocity = direction * _push + Random.insideUnitSphere * _spread + Vector3.up * _lift;
                piece.AddForce(velocity, ForceMode.VelocityChange);
                piece.AddTorque(Random.insideUnitSphere * (splinter ? _splinterSpin : _spin), ForceMode.VelocityChange);
            }
        }

        /// <summary>Сразу ставит сломанную дверь: обломки лежат кучей и не участвуют в физике. Для восстановления из сохранения.</summary>
        public void SnapBroken()
        {
            if (!TryBeginBreak()) return;
            if (_restPositions == null || _restPositions.Length != _pieces.Length
                || _restRotations == null || _restRotations.Length != _pieces.Length)
            {
                Debug.LogError($"{nameof(BreakableDoor)} на {name}: позы обломков не записаны, куски остаются на месте двери.", this);
                return;
            }

            for (int i = 0; i < _pieces.Length; i++)
            {
                // С интерполяцией Rigidbody возвращает transform в свою прежнюю позу, поэтому ставим позу и телу.
                Rigidbody piece = _pieces[i];
                piece.interpolation = RigidbodyInterpolation.None;
                piece.transform.SetLocalPositionAndRotation(_restPositions[i], _restRotations[i]);
                piece.position = piece.transform.position;
                piece.rotation = piece.transform.rotation;
            }
        }

        private bool TryBeginBreak()
        {
            if (_broken) return false;
            if (_solid == null || _pieces == null || _pieces.Length == 0)
            {
                Debug.LogError($"{nameof(BreakableDoor)} на {name}: не назначены коллайдер или куски.", this);
                return false;
            }

            _broken = true;
            _solid.enabled = false;
            return true;
        }

        // Коробки кусков в сборе пересекаются по зубцам излома: без этого физика расталкивает их при сломе.
        private void IgnoreCollisionsBetweenPieces()
        {
            for (int a = 0; a < _pieces.Length; a++)
            {
                Collider[] collidersA = _pieces[a].GetComponents<Collider>();
                for (int b = a + 1; b < _pieces.Length; b++)
                {
                    foreach (Collider colliderA in collidersA)
                    foreach (Collider colliderB in _pieces[b].GetComponents<Collider>())
                        Physics.IgnoreCollision(colliderA, colliderB);
                }
            }
        }
    }
}

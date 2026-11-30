using System.Collections;
using DI;
using UnityEngine;
using UnityEngine.Events;
using Zenject;

namespace NightCycle
{
    /// <summary>
    /// Поездка игрока на кабине лифта. StartRide делает игрока дочерним объектом кабины и запускает события старта
    /// и середины поездки. Когда запускать поездку, решает внешний триггер (например, TimedPlayerTrigger в кабине).
    /// </summary>
    public class ElevatorRide : MonoBehaviour
    {
        /// <summary>Кабина, которую двигает анимация. Игрок на время поездки становится её дочерним объектом.</summary>
        [SerializeField] private Transform _cabin;

        /// <summary>Через сколько секунд после старта вызывается _onRideMidpoint.</summary>
        [SerializeField, Min(0f)] private float _midpointDelay = 1f;

        /// <summary>Старт поездки: анимация кабины, стена на открытой стороне и всё, что должно случиться одновременно.</summary>
        [SerializeField] private UnityEvent _onRideStarted;

        /// <summary>Середина поездки, например затемнение и переход на следующую сцену.</summary>
        [SerializeField] private UnityEvent _onRideMidpoint;

        private IPlayerProvider _playerProvider;
        private bool _riding;

        [Inject]
        private void Construct(IPlayerProvider playerProvider)
        {
            _playerProvider = playerProvider;
        }

        /// <summary>Запускает поездку один раз. Повторные вызовы игнорируются.</summary>
        public void StartRide()
        {
            if (_riding)
                return;

            PlayerView player = _playerProvider.PlayerView;
            if (player == null)
            {
                Debug.LogWarning("ElevatorRide: игрока нет в сцене, поездка не начата.", this);
                return;
            }

            _riding = true;
            // Без привязки CharacterController отстаёт от пола, который разгоняется быстрее свободного падения, и повисает в воздухе.
            player.transform.SetParent(_cabin, true);
            _onRideStarted.Invoke();
            StartCoroutine(InvokeMidpoint());
        }

        private IEnumerator InvokeMidpoint()
        {
            yield return new WaitForSeconds(_midpointDelay);
            _onRideMidpoint.Invoke();
        }

        private void LateUpdate()
        {
            // Коллайдеры кабины двигает аниматор, а физика узнаёт об этом только на следующем шаге симуляции.
            // CharacterController игрока тогда сталкивается с полом в старой позиции и подпрыгивает; синхронизация
            // после анимации даёт ему на следующем кадре актуальный пол.
            if (_riding)
                Physics.SyncTransforms();
        }
    }
}

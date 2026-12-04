using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace NightCycle
{
    /// <summary>
    /// Приход Александра в HoM без катсцены: дверь разлетается, он входит и сразу идёт за Бет.
    /// Запускается один раз; что происходит в сцене на каждом шаге, задают события.
    /// </summary>
    public class AlexanderDoorEntrance : MonoBehaviour
    {
        private const string WalkTrigger = "walk";

        /// <summary>Входная дверь, которую разносит Александр.</summary>
        [SerializeField] private BreakableDoor _door;
        /// <summary>Александр с NavMeshAgent (AlexanderRoot). До прихода выключен и стоит за дверью на NavMesh.</summary>
        [SerializeField] private NavigationController _alexander;
        /// <summary>Аниматор модели Александра: Idle по умолчанию и триггер walk в шаг.</summary>
        [SerializeField] private Animator _animator;
        /// <summary>Порог двери: Александр вошёл, когда пересёк плоскость точки по её оси Z (Z смотрит в дом).</summary>
        [SerializeField] private Transform _threshold;

        /// <summary>Пауза между сломом двери и первым шагом Александра, с.</summary>
        [Header("Тайминг")]
        [SerializeField] private float _enterDelay = 0.1f;

        /// <summary>В момент слома двери: музыка, окна, люки, тряска камеры.</summary>
        [Header("События")]
        [SerializeField] private UnityEvent _onBreak;
        /// <summary>Александр переступил порог: барьер в проёме, музыка погони, подсказка бега, сохранение.</summary>
        [SerializeField] private UnityEvent _onEntered;

        private bool _played;

        /// <summary>Запускает приход. Повторный вызов ничего не делает.</summary>
        public void Play()
        {
            if (_played) return;
            if (_door == null || _alexander == null || _animator == null || _threshold == null)
            {
                Debug.LogError($"{nameof(AlexanderDoorEntrance)} на {name}: не назначены дверь, Александр, аниматор или порог.", this);
                return;
            }

            _played = true;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _door.Break();
            _alexander.gameObject.SetActive(true);
            _onBreak.Invoke();

            yield return new WaitForSeconds(_enterDelay);

            // Погоня начинается сразу: Александр идёт за Бет от двери, а порог только отмечает момент входа.
            _animator.SetTrigger(WalkTrigger);
            _alexander.MovePlayer();

            Transform alexander = _alexander.agent.transform;
            while (!IsInside(alexander.position)) yield return null;
            _onEntered.Invoke();
        }

        private bool IsInside(Vector3 position)
        {
            return Vector3.Dot(position - _threshold.position, _threshold.forward) > 0f;
        }
    }
}

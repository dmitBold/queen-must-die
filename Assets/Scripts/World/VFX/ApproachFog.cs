using UnityEngine;
using UnityEngine.Events;
using Zenject;

namespace NightCycle
{
    /// <summary>
    /// Туман, который сгущается по мере того, как Бет идёт от начала пути к его концу: заполнение равно
    /// пройденной доле пути и никогда не убывает. На заданной доле пути один раз вызывает событие.
    /// Управляет темпом испускания всех систем частиц в дочерних объектах; prewarm у них должен быть выключен.
    /// </summary>
    public class ApproachFog : MonoBehaviour
    {
        /// <summary>Начало пути: здесь тумана ещё нет. Путь считается по горизонтали.</summary>
        [SerializeField] private Transform _pathStart;

        /// <summary>Конец пути: здесь туман заполняет всё.</summary>
        [SerializeField] private Transform _pathEnd;

        /// <summary>Доля пути, на которой один раз срабатывает _onThresholdReached.</summary>
        [SerializeField, Range(0f, 1f)] private float _threshold = 0.25f;

        /// <summary>Вызывается один раз, когда Бет впервые прошла долю пути _threshold.</summary>
        [SerializeField] private UnityEvent _onThresholdReached;

        private FirstPersonController _player;
        private ParticleSystem[] _systems;
        private float[] _baseRates;
        private float _fill = -1f;
        private bool _thresholdReached;

        [Inject]
        private void Construct(FirstPersonController player)
        {
            _player = player;
        }

        private void Awake()
        {
            if (_pathStart == null || _pathEnd == null)
            {
                Debug.LogError($"{nameof(ApproachFog)}: не назначены начало или конец пути на объекте {name}.", this);
                enabled = false;
                return;
            }

            _systems = GetComponentsInChildren<ParticleSystem>(true);
            _baseRates = new float[_systems.Length];
            for (int i = 0; i < _systems.Length; i++)
            {
                var emission = _systems[i].emission;
                _baseRates[i] = emission.rateOverTimeMultiplier;
            }
            ApplyFill(0f);
        }

        private void Update()
        {
            float progress = GetProgress(_player.transform.position);
            if (progress > _fill) ApplyFill(progress);

            if (!_thresholdReached && progress >= _threshold)
            {
                _thresholdReached = true;
                _onThresholdReached?.Invoke();
            }
        }

        private float GetProgress(Vector3 position)
        {
            Vector3 path = Vector3.ProjectOnPlane(_pathEnd.position - _pathStart.position, Vector3.up);
            Vector3 walked = Vector3.ProjectOnPlane(position - _pathStart.position, Vector3.up);
            return Mathf.Clamp01(Vector3.Dot(walked, path) / path.sqrMagnitude);
        }

        private void ApplyFill(float fill)
        {
            _fill = fill;
            for (int i = 0; i < _systems.Length; i++)
            {
                var emission = _systems[i].emission;
                emission.rateOverTimeMultiplier = _baseRates[i] * fill;
            }
        }
    }
}

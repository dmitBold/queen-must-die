using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Zenject;
using FMOD;
using FMODUnity;

namespace NightCycle
{
    /// <summary>
    /// Глаз, появляющийся за спиной игрока, в HoMScene и пещере.
    /// Слежение за игроком — EyeConstraint и AimConstraint на этом же объекте.
    /// </summary>
    public class EyeApparition : MonoBehaviour
    {
        private const int OverlapBufferSize = 32;
        private const float AngleStep = 15f;
        private const float DistanceStep = 0.5f;
        private const float RetryInterval = 0.25f;
        private const float NavMeshSnapRadius = 0.4f;
        private const float NavMeshFeetSearchRadius = 3f;
        private const float MaxFloorHeightDifference = 0.6f;

        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        [SerializeField] private Renderer _renderer;

        [Header("Точка появления")]
        [Tooltip("Минимальное расстояние от игрока, м")]
        [SerializeField] private float _minDistance = 2f;
        [Tooltip("Максимальное расстояние от игрока, м")]
        [SerializeField] private float _maxDistance = 4.5f;
        [Tooltip("Насколько можно отклониться от направления строго за спину, градусы. Больше 110 — глаз может появиться в поле зрения")]
        [SerializeField] private float _maxAngleFromBack = 110f;
        [Tooltip("Высота центра глаза над полом, м")]
        [SerializeField] private float _eyeHeight = 1.5f;
        [Tooltip("Радиус глаза с запасом: в этом радиусе не должно быть геометрии, м")]
        [SerializeField] private float _clearRadius = 0.5f;
        [Tooltip("Минимальное расстояние от края NavMesh, то есть от стен, м")]
        [SerializeField] private float _wallMargin = 0.45f;
        [Tooltip("Предметы крупнее этого размера не проверяются по bounds: это стены и пол, у них есть коллайдеры, м")]
        [SerializeField] private float _maxPropSize = 3f;

        [Header("Поведение")]
        [Tooltip("Если игрок подошёл ближе, глаз перелетает за спину, м")]
        [SerializeField] private float _keepOutDistance = 1.5f;
        [Tooltip("Длительность появления, сек")]
        [SerializeField] private float _appearTime = 0.6f;
        [Tooltip("Длительность исчезновения при перелёте, сек")]
        [SerializeField] private float _relocateFadeTime = 0.35f;
        [Tooltip("Длительность финального растворения, сек")]
        [SerializeField] private float _evaporateTime = 1.8f;

        [Header("Звук")]
        [SerializeField] public EventReference EyeAppearance;
        [SerializeField] public EventReference EyeDisappearance;

        private readonly Collider[] _overlaps = new Collider[OverlapBufferSize];
        private readonly RaycastHit[] _rayHits = new RaycastHit[OverlapBufferSize];
        private readonly List<Bounds> _propBounds = new List<Bounds>();

        private FirstPersonController _firstPerson;
        private CleanupManager _cleanupManager;
        private Transform _body;
        private Transform _playerRoot;
        private MaterialPropertyBlock _block;
        private Coroutine _routine;
        private float _dissolve = 1f;

        [Inject]
        public void Construct(FirstPersonController firstPerson, [InjectOptional] CleanupManager cleanupManager)
        {
            _firstPerson = firstPerson;
            _cleanupManager = cleanupManager;
        }

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            ApplyDissolve(1f);
        }

        private void Start()
        {
            // Тело, а не Camera.main: во вступлении и катсценах камера стоит отдельно от игрока.
            _body = _firstPerson.transform;
            _playerRoot = _body.root;
            if (_cleanupManager == null) return;
            _cleanupManager.BlackoutCompleted.AddListener(Appear);
            _cleanupManager.LightsRestored.AddListener(Evaporate);
        }

        private void OnDestroy()
        {
            if (_cleanupManager == null) return;
            _cleanupManager.BlackoutCompleted.RemoveListener(Appear);
            _cleanupManager.LightsRestored.RemoveListener(Evaporate);
        }

        private void Appear()
        {
            Restart(HauntRoutine());
        }

        internal void Evaporate()
        {
            if (_world != null && !_world.caveEye.relocating) PlayEyeEvent(EyeDisappearance);
            Restart(DissolveRoutine(1f, _evaporateTime));
        }

        private void Restart(IEnumerator routine)
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(routine);
        }

        private void PlayEyeEvent(EventReference ev)
        {
            RuntimeManager.PlayOneShot(ev, transform.position);
        }

        private Core.WorldState _world;

        internal void RunTimed(Core.WorldState world)
        {
            _world = world;
            var state = world.caveEye;
            if (state.placed)
            {
                transform.position = state.position;
                ApplyDissolve(state.dissolve);
                if (state.remaining <= 0f)
                {
                    Restart(DissolveRoutine(1f, _evaporateTime * (1f - _dissolve)));
                    return;
                }
            }
            Restart(HauntRoutine(state.placed));
        }

        private IEnumerator HauntRoutine(bool resume = false)
        {
            while (true)
            {
                if (!resume)
                {
                    Vector3 spot;
                    while (!TryFindSpot(out spot))
                        yield return new WaitForSeconds(RetryInterval);

                    transform.position = spot;
                    if (_world != null)
                    {
                        _world.caveEye.placed = true;
                        _world.caveEye.position = spot;
                        _world.caveEye.relocating = false;
                    }
                    PlayEyeEvent(EyeAppearance);
                }
                else if (_world.caveEye.relocating)
                {
                    resume = false;
                    yield return DissolveRoutine(1f, _relocateFadeTime * (1f - _dissolve));
                    continue;
                }
                resume = false;
                yield return DissolveRoutine(0f, _appearTime * _dissolve);

                while (Vector3.ProjectOnPlane(_body.position - transform.position, Vector3.up).sqrMagnitude > _keepOutDistance * _keepOutDistance)
                    yield return null;

                if (_world != null) _world.caveEye.relocating = true;
                PlayEyeEvent(EyeDisappearance);
                yield return DissolveRoutine(1f, _relocateFadeTime);
            }
        }

        private IEnumerator DissolveRoutine(float target, float duration)
        {
            float from = _dissolve;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                ApplyDissolve(Mathf.Lerp(from, target, t / duration));
                yield return null;
            }
            ApplyDissolve(target);
        }

        private void ApplyDissolve(float value)
        {
            _dissolve = value;
            if (_world != null) _world.caveEye.dissolve = value;
            _renderer.enabled = value < 1f;
            _renderer.GetPropertyBlock(_block);
            _block.SetFloat(DissolveId, value);
            _renderer.SetPropertyBlock(_block);
        }

        /// <summary>
        /// Ищет точку за спиной: сначала строго сзади и подальше, затем всё шире и ближе.
        /// </summary>
        private bool TryFindSpot(out Vector3 spot)
        {
            spot = default;
            Vector3 origin = _body.position;
            if (_world == null)
            {
                if (!NavMesh.SamplePosition(origin, out NavMeshHit feet, NavMeshFeetSearchRadius, NavMesh.AllAreas)) return false;
                origin = feet.position;
            }
            else if (Physics.Raycast(origin + Vector3.up * 0.2f, Vector3.down, out RaycastHit floor,
                         NavMeshFeetSearchRadius, ~0, QueryTriggerInteraction.Ignore))
                origin = floor.point;

            Vector3 back = -Vector3.ProjectOnPlane(_body.forward, Vector3.up).normalized;

            CollectPropBounds();
            float sign = Random.value < 0.5f ? -1f : 1f;
            for (float angle = 0f; angle <= _maxAngleFromBack; angle += AngleStep)
            {
                for (int side = 0; side < (angle > 0f ? 2 : 1); side++)
                {
                    Vector3 direction = Quaternion.AngleAxis(angle * sign * (side == 0 ? 1f : -1f), Vector3.up) * back;
                    for (float distance = _maxDistance; distance >= _minDistance; distance -= DistanceStep)
                    {
                        if (IsValidSpot(origin, origin + direction * distance, out spot)) return true;
                    }
                }
            }
            return false;
        }

        private bool IsValidSpot(Vector3 feet, Vector3 candidate, out Vector3 eyePoint)
        {
            eyePoint = default;

            Vector3 view = feet + Vector3.up * _eyeHeight;
            if (_world != null)
            {
                // В Cave Day 1 нет NavMesh. Проверяем опору на уровне пола игрока.
                if (!Physics.Raycast(candidate + Vector3.up * MaxFloorHeightDifference, Vector3.down,
                        out RaycastHit floor, 2f * MaxFloorHeightDifference, ~0, QueryTriggerInteraction.Ignore)
                    || floor.normal.y < 0.7f) return false;
                eyePoint = floor.point + Vector3.up * _eyeHeight;
            }
            else
            {
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit ground, NavMeshSnapRadius, NavMesh.AllAreas)) return false;
                if (Mathf.Abs(ground.position.y - feet.y) > MaxFloorHeightDifference) return false;
                if (NavMesh.Raycast(feet, ground.position, out _, NavMesh.AllAreas)) return false;
                if (NavMesh.FindClosestEdge(ground.position, out NavMeshHit edge, NavMesh.AllAreas) && edge.distance < _wallMargin) return false;
                eyePoint = ground.position + Vector3.up * _eyeHeight;
            }

            int count = Physics.OverlapSphereNonAlloc(eyePoint, _clearRadius, _overlaps, ~0, QueryTriggerInteraction.Ignore);
            if (count == OverlapBufferSize) return false;
            for (int i = 0; i < count; i++)
            {
                if (_overlaps[i].transform.root != _playerRoot && !_overlaps[i].transform.IsChildOf(transform)) return false;
            }

            Vector3 toEye = eyePoint - view;
            int hits = Physics.RaycastNonAlloc(view, toEye.normalized, _rayHits, toEye.magnitude, ~0, QueryTriggerInteraction.Ignore);
            if (hits == OverlapBufferSize) return false;
            for (int i = 0; i < hits; i++)
            {
                if (_rayHits[i].transform.root != _playerRoot) return false;
            }

            float clearSqr = _clearRadius * _clearRadius;
            foreach (Bounds bounds in _propBounds)
            {
                if (bounds.SqrDistance(eyePoint) < clearSqr) return false;
            }
            return true;
        }

        // У части реквизита нет коллайдеров, физика его не увидит. Собираем заново при каждом
        // поиске: убранные игроком предметы к этому моменту уже выключены.
        private void CollectPropBounds()
        {
            _propBounds.Clear();
            foreach (MeshRenderer mesh in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (mesh == _renderer || !mesh.enabled || mesh.transform.root == _playerRoot) continue;
                Bounds bounds = mesh.bounds;
                if (Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) <= _maxPropSize) _propBounds.Add(bounds);
            }
        }
    }
}

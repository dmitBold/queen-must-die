using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Core
{
    /// <summary>
    /// Бюджет realtime-теней для Point/Spot огней. Живёт в ProjectContext (один на всю игру, переживает смену сцен).
    ///
    /// Тени остаются у лучших по рангу огней (ближе к камере, с гистерезисом), остальные теней не получают.
    /// Лимиты: число огней, число shadow-карт (Point = 6, Spot = 1) и доля площади shadow-атласа URP в пикселях.
    /// Пока они выполнены, URP не режет разрешение и не выкидывает карты (предупреждения про атлас).
    ///
    /// Смена состояния плавная: тень появляется и гаснет через Light.shadowStrength за Fade Time.
    /// Место в атласе освобождается, когда тень погасла, а новый огонь входит, когда место свободно,
    /// поэтому в момент перехода атлас не переполняется. Огонь с shadowStrength = 0 URP не рендерит.
    ///
    /// Не привязан к сцене. Огонь не претендует на слот, если он слабее порога Intensity, больше порога Range
    /// или целиком дальше QualitySettings.shadowDistance. Тег Ignore Tag на свете или его родителе: бюджет огонь не трогает.
    /// Огни кэшируются и перечитываются раз в Rescan Interval, ранжирование идёт раз в Rank Interval по кэшу.
    /// </summary>
    [DisallowMultipleComponent]
    public class ShadowLightBudget : MonoBehaviour
    {
        [Header("Бюджет")]
        [Tooltip("Сколько огней одновременно могут отбрасывать realtime-тени")]
        [SerializeField, Min(0)] private int _maxShadowedLights = 6;
        [Tooltip("Сколько shadow-карт суммарно (Point = 6, Spot = 1). Каждая карта это отдельный проход рендера теней")]
        [SerializeField, Min(0)] private int _maxShadowMaps = 30;
        [Tooltip("Какую долю площади shadow-атласа URP можно занять (разрешение тира огня в квадрате на число карт)")]
        [SerializeField, Range(0.2f, 1f)] private float _atlasFill = 0.75f;
        [Tooltip("От чего считать расстояние. Пусто — основная камера (Camera.main)")]
        [SerializeField] private Transform _focus;

        [Header("Правила допуска")]
        [Tooltip("Огни слабее этого порога теней не получают. 0 — правило выключено")]
        [SerializeField, Min(0f)] private float _minIntensity = 3f;
        [Tooltip("Огни с Range больше порога теней не получают. 0 — правило выключено")]
        [SerializeField, Min(0f)] private float _maxRange = 40f;
        [Tooltip("Огни, чья сфера действия целиком дальше QualitySettings.shadowDistance от камеры, теней не получают")]
        [SerializeField] private bool _cullBeyondShadowDistance = true;
        [Tooltip("Тег на огне или его родителе: бюджет такой огонь не трогает")]
        [SerializeField] private string _ignoreTag = "IgnoreShadowBudget";

        [Header("Плавность")]
        [Tooltip("За сколько секунд тень появляется или гаснет. 0 — мгновенно")]
        [SerializeField, Min(0f)] private float _fadeTime = 0.5f;
        [Tooltip("Защита от мерцания: у огня, который уже со слотом, расстояние умножается на это число")]
        [SerializeField, Range(0.3f, 1f)] private float _stickiness = 0.7f;

        [Header("Частота обновления")]
        [Tooltip("Как часто пересчитывать, каким огням оставить тени, с")]
        [SerializeField, Min(0.05f)] private float _rankInterval = 0.25f;
        [Tooltip("Как часто заново искать огни в сцене (комнаты включаются и выключаются), с")]
        [SerializeField, Min(0.5f)] private float _rescanInterval = 2f;
        [Tooltip("Смещение камеры с прошлого пересчёта, при котором пересчёт делается сразу (телепорт), м")]
        [SerializeField, Min(0.5f)] private float _jumpDistance = 4f;

        private sealed class Entry
        {
            public int Id;
            public Light Light;
            public UniversalAdditionalLightData Data;
            public LightShadows OriginalMode;
            public float OriginalStrength;
            public bool Ignored;
            public bool Wanted;
            public bool Keep;
            public bool Animating;
            public float Fade;
            public float Score;
        }

        private const int PointShadowMaps = 6;

        private static readonly Comparison<Entry> ByScore = (a, b) => a.Score.CompareTo(b.Score);

        private readonly Dictionary<int, Entry> _byId = new Dictionary<int, Entry>();
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<Entry> _active = new List<Entry>();
        private readonly List<Entry> _ranked = new List<Entry>();
        private readonly List<Entry> _animating = new List<Entry>();
        private readonly int[] _tierResolution = new int[3];

        private Camera _camera;
        private Vector3 _lastRankPosition;
        private float _nextRescan;
        private float _nextRank;
        private long _atlasPixels;

        /// <summary>Сколько огней сейчас с тенями (включая гаснущие, они ещё занимают атлас).</summary>
        public int ShadowedCount { get; private set; }

        /// <summary>Сколько shadow-карт сейчас занято огнями под управлением бюджета.</summary>
        public int ShadowMapCount { get; private set; }

        /// <summary>Сколько огней вообще под управлением бюджета (без тега-исключения).</summary>
        public int ManagedCount { get; private set; }

        /// <summary>Пересчитать бюджет в ближайшем кадре (например, после включения комнаты).</summary>
        public void ForceRefresh()
        {
            _nextRescan = 0f;
            _nextRank = 0f;
        }

        private void OnEnable()
        {
            ForceRefresh();
        }

        private void OnDisable()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                if (e.Light != null && !e.Ignored)
                {
                    e.Light.shadowStrength = e.OriginalStrength;
                    e.Light.shadows = e.OriginalMode;
                }
            }

            _entries.Clear();
            _byId.Clear();
            _active.Clear();
            _ranked.Clear();
            _animating.Clear();
            ShadowedCount = 0;
            ShadowMapCount = 0;
            ManagedCount = 0;
        }

        private void Update()
        {
            float now = Time.unscaledTime;

            if (now >= _nextRescan)
            {
                Rescan();
                _nextRescan = now + _rescanInterval;
                _nextRank = 0f;
            }

            Transform focus = ResolveFocus();
            if (focus != null)
            {
                Vector3 position = focus.position;
                bool jumped = (position - _lastRankPosition).sqrMagnitude > _jumpDistance * _jumpDistance;
                if (now >= _nextRank || jumped)
                {
                    Rank(position);
                    _lastRankPosition = position;
                    _nextRank = now + _rankInterval;
                }
            }

            if (_animating.Count > 0)
            {
                Animate(Time.unscaledDeltaTime);
            }
        }

        private Transform ResolveFocus()
        {
            if (_focus != null)
            {
                return _focus;
            }

            if (_camera == null)
            {
                _camera = Camera.main;
            }

            return _camera != null ? _camera.transform : null;
        }

        private void ReadPipeline()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null)
            {
                _atlasPixels = long.MaxValue;
                _tierResolution[0] = _tierResolution[1] = _tierResolution[2] = 256;
                return;
            }

            long atlas = asset.additionalLightsShadowmapResolution;
            _atlasPixels = (long)(atlas * atlas * _atlasFill);
            _tierResolution[0] = asset.additionalLightsShadowResolutionTierLow;
            _tierResolution[1] = asset.additionalLightsShadowResolutionTierMedium;
            _tierResolution[2] = asset.additionalLightsShadowResolutionTierHigh;
        }

        private void Rescan()
        {
            ReadPipeline();

            Light[] found = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                Light light = found[i];
                if (!IsManageable(light) || _byId.ContainsKey(light.GetInstanceID()))
                {
                    continue;
                }

                var entry = new Entry
                {
                    Id = light.GetInstanceID(),
                    Light = light,
                    OriginalMode = light.shadows,
                    OriginalStrength = light.shadowStrength,
                    Ignored = HasIgnoreTag(light),
                };
                light.TryGetComponent(out entry.Data);
                _byId.Add(entry.Id, entry);
                _entries.Add(entry);

                if (!entry.Ignored)
                {
                    // Новый огонь начинает без тени и входит в бюджет плавно: атлас не переполняется в первом кадре.
                    light.shadows = LightShadows.None;
                }
            }

            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i].Light == null)
                {
                    _byId.Remove(_entries[i].Id);
                    _entries.RemoveAt(i);
                }
            }
        }

        private static bool IsManageable(Light light)
        {
            return light.type != LightType.Directional
                && light.bakingOutput.lightmapBakeType != LightmapBakeType.Baked
                && light.shadows != LightShadows.None;
        }

        private bool HasIgnoreTag(Light light)
        {
            if (string.IsNullOrEmpty(_ignoreTag))
            {
                return false;
            }

            try
            {
                for (Transform t = light.transform; t != null; t = t.parent)
                {
                    if (t.CompareTag(_ignoreTag))
                    {
                        return true;
                    }
                }
            }
            catch (UnityException)
            {
                // Тег не заведён в проекте: правило-исключение просто не работает.
                _ignoreTag = null;
            }

            return false;
        }

        private bool IsEligible(Light light, Vector3 camera, float shadowDistance)
        {
            if (_minIntensity > 0f && light.intensity < _minIntensity)
            {
                return false;
            }

            if (_maxRange > 0f && light.range > _maxRange)
            {
                return false;
            }

            if (_cullBeyondShadowDistance && shadowDistance > 0f
                && Vector3.Distance(light.transform.position, camera) - light.range > shadowDistance)
            {
                return false;
            }

            return true;
        }

        private static int MapCount(Entry e)
        {
            return e.Light.type == LightType.Point ? PointShadowMaps : 1;
        }

        // Разрешение одной карты так, как его запрашивает URP: тир из asset или, для кастомного тира, значение самого огня.
        private int Resolution(Entry e)
        {
            int tier = e.Data != null
                ? e.Data.additionalLightsShadowResolutionTier
                : UniversalAdditionalLightData.AdditionalLightsShadowDefaultResolutionTier;

            if (tier < 0)
            {
                int custom = e.Light.shadowCustomResolution;
                return custom > 0 ? custom : _tierResolution[2];
            }

            return _tierResolution[Mathf.Clamp(tier, 0, 2)];
        }

        private long Pixels(Entry e)
        {
            long res = Resolution(e);
            return res * res * MapCount(e);
        }

        private void Rank(Vector3 camera)
        {
            float shadowDistance = QualitySettings.shadowDistance;
            _ranked.Clear();
            _active.Clear();
            int managed = 0;

            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i];
                Light light = e.Light;
                if (light == null || e.Ignored)
                {
                    continue;
                }

                managed++;
                if (!light.isActiveAndEnabled)
                {
                    continue;
                }

                _active.Add(e);
                e.Keep = false;
                if (!IsEligible(light, camera, shadowDistance))
                {
                    continue;
                }

                float distance = Vector3.Distance(light.transform.position, camera);
                e.Score = (e.Wanted || e.Fade > 0f) ? distance * _stickiness : distance;
                _ranked.Add(e);
            }

            _ranked.Sort(ByScore);

            // Идеальный набор: по рангу, пока влезают все три лимита.
            int lights = 0;
            int maps = 0;
            long pixels = 0;
            for (int i = 0; i < _ranked.Count; i++)
            {
                Entry e = _ranked[i];
                int cost = MapCount(e);
                long px = Pixels(e);
                if (lights < _maxShadowedLights && maps + cost <= _maxShadowMaps && pixels + px <= _atlasPixels)
                {
                    e.Keep = true;
                    lights++;
                    maps += cost;
                    pixels += px;
                }
            }

            // Не вошедшие начинают гаснуть; пока тень не погасла, она занимает место в атласе.
            for (int i = 0; i < _active.Count; i++)
            {
                if (!_active[i].Keep)
                {
                    SetWanted(_active[i], false);
                }
            }

            int occLights = 0;
            int occMaps = 0;
            long occPixels = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                Entry e = _active[i];
                if (e.Wanted || e.Fade > 0f)
                {
                    occLights++;
                    occMaps += MapCount(e);
                    occPixels += Pixels(e);
                }
            }

            // Новые входят, только если место реально свободно (с учётом ещё гаснущих).
            for (int i = 0; i < _ranked.Count; i++)
            {
                Entry e = _ranked[i];
                if (!e.Keep || e.Wanted || e.Fade > 0f)
                {
                    continue;
                }

                int cost = MapCount(e);
                long px = Pixels(e);
                if (occLights < _maxShadowedLights && occMaps + cost <= _maxShadowMaps && occPixels + px <= _atlasPixels)
                {
                    SetWanted(e, true);
                    occLights++;
                    occMaps += cost;
                    occPixels += px;
                }
            }

            ManagedCount = managed;
            ShadowedCount = occLights;
            ShadowMapCount = occMaps;
        }

        private void SetWanted(Entry e, bool wanted)
        {
            if (e.Wanted == wanted)
            {
                return;
            }

            e.Wanted = wanted;
            if (!e.Animating)
            {
                e.Animating = true;
                _animating.Add(e);
            }
        }

        private void Animate(float deltaTime)
        {
            float step = _fadeTime > 0f ? deltaTime / _fadeTime : 1f;
            for (int i = _animating.Count - 1; i >= 0; i--)
            {
                Entry e = _animating[i];
                if (e.Light == null)
                {
                    e.Animating = false;
                    _animating.RemoveAt(i);
                    continue;
                }

                float target = e.Wanted ? 1f : 0f;
                e.Fade = Mathf.MoveTowards(e.Fade, target, step);
                Apply(e);

                if (Mathf.Approximately(e.Fade, target))
                {
                    e.Animating = false;
                    _animating.RemoveAt(i);
                }
            }
        }

        private static void Apply(Entry e)
        {
            if (e.Fade > 0f)
            {
                if (e.Light.shadows != e.OriginalMode)
                {
                    e.Light.shadows = e.OriginalMode;
                }

                float t = e.Fade;
                e.Light.shadowStrength = e.OriginalStrength * (t * t * (3f - 2f * t));
            }
            else
            {
                e.Light.shadows = LightShadows.None;
                e.Light.shadowStrength = e.OriginalStrength;
            }
        }
    }
}

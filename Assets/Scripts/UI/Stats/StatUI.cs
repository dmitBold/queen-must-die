using Core;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace UI
{
    public class StatUI : MonoBehaviour
    {
        [SerializeField] Image background;
        [SerializeField] Image fill;
        // Ќеоб€зательный барабан: если назначен, значение показывает он, а fill гаситс€. Ќе назначен Ч работает fill.
        [SerializeField] private DrumCounter counter;
        //[SerializeField] Image icon;

        [SerializeField] StatVisualData visualData;

        [SerializeField] private WorldState worldStateManual;   // ручное назначение
        [InjectOptional] private WorldState worldStateInjected; // инжект из контекста

        private WorldState worldState =>
            worldStateManual != null ? worldStateManual : worldStateInjected;

        [SerializeField] float smoothSpeed = 5f;

        float targetFill;
        int lastValue;
        Image wave;
        Material waveMaterial;
        float waveTime;
        const float WaveDuration = 1.15f;

        void ShowWave(Color32 tint)
        {
            if (wave == null)
            {
                var shader = Resources.Load<Shader>("StatContourWave");
                if (shader == null) return;
                waveMaterial = new Material(shader);
                var layer = new GameObject("Stat contour wave", typeof(RectTransform), typeof(Image));
                layer.layer = background.gameObject.layer;
                wave = layer.GetComponent<Image>();
                wave.raycastTarget = false;
                wave.material = waveMaterial;
                wave.preserveAspect = background.preserveAspect;
                var rect = wave.rectTransform;
                rect.SetParent(background.rectTransform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }

            wave.sprite = background.overrideSprite;
            tint.a = 0;
            wave.color = tint;
            waveTime = 0f;
            wave.enabled = true;
        }

        void UpdateWave()
        {
            waveTime += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, waveTime / WaveDuration);
            wave.rectTransform.localScale = Vector3.one * (1f + .26f * t);
            var tint = wave.color;
            tint.a = Mathf.Min(Mathf.Clamp01(t * 4f), Mathf.Clamp01((1f - t) * 4f))
                * Mathf.Lerp(1f, .86f, (t - .5f) * 4f);
            wave.color = tint;
            if (waveTime >= WaveDuration) wave.enabled = false;
        }

        void OnDisable()
        {
            if (wave != null) wave.enabled = false;
        }

        void OnDestroy()
        {
            if (worldState != null)
            {
                worldState.OnStatChanged -= OnStatChanged;
                worldState.OnStatLocked -= OnStatLocked;
            }
            if (waveMaterial != null) Destroy(waveMaterial);
        }

        internal bool TryGetResource(out WorldState.Stats id, out DrumCounter drum)
        {
            drum = counter;
            id = visualData != null ? visualData.stat : default;
            return visualData != null && WorldState.IsResourceStat(id) && drum != null && drum.Template != null;
        }

        void Start()
        {
            worldState.OnStatChanged += OnStatChanged;
            //test
            worldState.OnStatLocked += OnStatLocked;
            //test
            ApplyVisual();
            // ѕри первом показе подсветка не нужна.
            UpdateTarget(false);
            if (counter == null && fill != null)
                fill.fillAmount = targetFill;
        }

        void Update()
        {
            if (wave != null && wave.enabled) UpdateWave();

            if (counter != null || fill == null)
                return;

            fill.fillAmount = Mathf.Lerp(
                fill.fillAmount,
                targetFill,
                Time.deltaTime * smoothSpeed
            );
        }

        void ApplyVisual()
        {
            //if (icon != null && visualData.icon != null)
            //icon.sprite = visualData.icon;

            if (fill != null)
            {
                fill.color = visualData.fillColor;

                // Ѕарабан показывает значение сам, fill р€дом дал бы двойной показ.
                if (counter != null)
                    fill.enabled = false;
            }

            background.color = visualData.backgroundColor;

        }

        void UpdateTarget(bool animate = true)
        {
            int value = worldState.GetStatValue(visualData.stat);
            bool resource = WorldState.IsResourceStat(visualData.stat);
            if (counter != null)
                counter.SetValue(value, animate && !resource);

            if (animate && isActiveAndEnabled && value != lastValue)
            {
                Color32 tint = value > lastValue
                    ? new Color32(0x13, 0xA6, 0x75, 255)
                    : new Color32(0xA3, 0x14, 0x39, 255);
                if (resource && counter != null)
                    counter.ShowContour(tint);
                else if (!resource)
                    ShowWave(tint);
            }

            lastValue = value;
            targetFill = value / 100f;
        }

        public void Refresh()
        {
            UpdateTarget();
        }

        void OnStatChanged(WorldState.Stats stat)
        {
            if (stat == visualData.stat)
                UpdateTarget();
        }

        //test
        void OnStatLocked(WorldState.Stats stat)
        {
            if (stat != visualData.stat)
                return;

            ApplyLockedVisual();
        }

        void ApplyLockedVisual()
        {
            background.sprite = visualData.lockedIcon;
            if (fill != null)
                fill.color = visualData.lockColor;

            // «алоченный стат барабан показывает как 0.
            if (counter != null)
                counter.SetValue(0, false);

            //
            // animator?.SetTrigger("Lock");
        }
        //test

    }
}

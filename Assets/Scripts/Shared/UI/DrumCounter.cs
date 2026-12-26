using TMPro;
using UnityEngine;

namespace UI
{
    /// <summary>
    /// Счётчик с эффектом прокрутки барабана: показывает целое число, докручивая разряды до нового значения.
    /// Геймплейное значение меняется сразу, компонент отвечает только за то, что видит игрок.
    /// Оформление берётся с шаблонного текста: шрифт, размер, цвет и материал копируются в разряды.
    /// Расчёт колеса и отрисовка лежат в DrumCounter.Rolling.cs.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public partial class DrumCounter : MonoBehaviour
    {
        private const int DigitCount = 10;

        private enum State
        {
            Idle,
            Approaching,
            Settling
        }

        [Tooltip("Скорость, плавность и выброс. Один ассет на все счётчики, чтобы они крутились одинаково.")]
        [SerializeField] private DrumCounterSettings settings;

        [Tooltip("Шаблон оформления: с него копируются шрифт, размер, цвет и материал. После сборки объект выключается.")]
        [SerializeField] private TextMeshProUGUI template;
        internal TextMeshProUGUI Template => template;

        [Tooltip("Сколько разрядов может показать счётчик. Ведущие нули становятся прозрачными, место под них сохраняется.")]
        [SerializeField] private int maxDigits = 2;

        [Tooltip("Показывать знак минус для отрицательных чисел.")]
        [SerializeField] private bool allowNegative = false;

        private RectTransform viewport;
        private TextMeshProUGUI[] wheels;
        private RectTransform[] wheelRects;
        private TextMeshProUGUI signWheel;

        private float rowStep;
        private float digitWidth;
        private float baseAlpha = 1f;

        private float shown;
        private float velocity;
        private int target;

        // Точка, к которой едет барабан в Approaching (цель + выброс). Фиксируется один раз при смене цели:
        // если считать её каждый кадр от текущего shown, знак выброса меняется при пересечении цели.
        private float approachAim;

        private State state = State.Idle;
        private bool isBuilt;
        private bool hasValue;
        private bool hasOverflowWarning;
        private bool hasBuildError;

        private float MaxValue => Mathf.Pow(DigitCount, maxDigits) - 1f;

        private float MinValue => allowNegative ? -MaxValue : 0f;

        private void OnValidate()
        {
            maxDigits = Mathf.Clamp(maxDigits, 1, 6);
        }

        private void OnEnable()
        {
            if (!isBuilt)
            {
                Build();
            }

            Render();
        }

        private void OnDisable()
        {
            StopContour();
            // Пока счётчика не видно, барабан не догоняет значение: иначе при повторном показе он прыгнет из прошлого кадра.
            shown = target;
            velocity = 0f;
            state = State.Idle;

            Render();
        }

        private TextMeshProUGUI contour;
        private Color contourColor;
        private float contourTime;

        internal void ShowContour(Color color)
        {
            if (!isBuilt || !isActiveAndEnabled) return;

            if (contour == null)
            {
                // Keep the expanding outline outside the wheel viewport's RectMask2D.
                contour = Instantiate(template, transform);
                contour.name = "Digit contour";
                contour.gameObject.SetActive(true);
                contour.raycastTarget = false;
                contour.enableAutoSizing = false;
                contour.richText = true;
                contour.alignment = TextAlignmentOptions.Center;
                contour.textWrappingMode = TextWrappingModes.NoWrap;
                contour.overflowMode = TextOverflowModes.Overflow;
                contour.color = Color.white;
                contour.faceColor = new Color32(255, 255, 255, 0);
                contour.outlineWidth = .13f;
                var material = contour.fontMaterial;
                material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .75f);
                contour.UpdateMeshPadding();
            }

            string digits = target.ToString();
            var rect = contour.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(digits.Length * digitWidth, rowStep);
            rect.anchoredPosition = Vector2.right * ((viewport.rect.width - rect.sizeDelta.x) * .5f);
            contour.text = System.FormattableString.Invariant($"<mspace={digitWidth}>{digits}</mspace>");
            contourColor = color;
            contour.outlineColor = color;
            contour.fontMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, color);
            contourTime = 0f;
            contour.enabled = true;
            UpdateContour();
        }

        private void UpdateContour()
        {
            const float duration = 1.15f;
            contourTime += Time.unscaledDeltaTime;
            if (contourTime >= duration)
            {
                StopContour();
                return;
            }

            float t = Mathf.SmoothStep(0f, 1f, contourTime / duration);
            float intensity = Mathf.Clamp01(4f * Mathf.Min(t, 1f - t));
            contour.rectTransform.localScale = Vector3.one * (1f + .32f * t);
            contour.alpha = intensity * Mathf.Lerp(1f, .86f, (t - .5f) * 4f);
            TintDigits(Color.Lerp(template.color, contourColor, intensity));
        }

        private void StopContour()
        {
            if (contour == null || !contour.enabled) return;
            contour.enabled = false;
            TintDigits(template.color);
        }

        private void TintDigits(Color color)
        {
            foreach (var wheel in wheels)
            {
                color.a = wheel.alpha;
                wheel.color = color;
            }
        }

        /// <summary>
        /// Задаёт отображаемое значение. Анимация включается только при animate = true и не на первом присваивании:
        /// при первом показе счётчик сразу встаёт на нужное число, без прокрутки из нуля.
        /// Значение вне ёмкости счётчика обрезается по границам разрядов.
        /// </summary>
        public void SetValue(int value, bool animate = true)
        {
            value = ClampToCapacity(value);

            bool isFirstAssignment = !hasValue;
            bool isSameTarget = !isFirstAssignment && target == value;

            hasValue = true;
            target = value;

            if (!isActiveAndEnabled)
            {
                shown = value;
                velocity = 0f;
                state = State.Idle;
                return;
            }

            if (!isBuilt)
            {
                Build();
            }

            if (!isBuilt)
            {
                return;
            }

            if (isFirstAssignment || !animate)
            {
                shown = value;
                velocity = 0f;
                state = State.Idle;
                Render();
                return;
            }

            if (state == State.Idle && Mathf.Approximately(shown, value))
            {
                return;
            }

            // Повторный вызов с той же целью не перезапускает движение: иначе каждый такой вызов
            // заново вешал бы выброс на уже севший барабан.
            if (state != State.Idle && isSameTarget)
            {
                return;
            }

            // Скорость не обнуляется: серия «прибавили, отняли, прибавили» продолжает движение с уже набранной скоростью,
            // поэтому барабан не дёргается при каждой смене цели.
            // Точка выброса считается здесь один раз, а не каждый кадр в Update.
            approachAim = value + Mathf.Sign(value - shown) * ResolveOvershoot();
            state = State.Approaching;
        }

        private int ClampToCapacity(int value)
        {
            int capacity = (int)MaxValue;
            int floor = (int)MinValue;

            if (value > capacity || value < floor)
            {
                WarnOverflow();
            }

            return Mathf.Clamp(value, floor, capacity);
        }

        private void WarnOverflow()
        {
            if (hasOverflowWarning)
            {
                return;
            }

            hasOverflowWarning = true;
            Debug.LogWarning($"{nameof(DrumCounter)}: значение не влезает в {maxDigits} разряда, показ обрезан. Увеличь maxDigits.", this);
        }
    }
}

using Cards;
using Core;
using TMPro;
using UnityEngine;

namespace Choices
{
    public sealed class ResourceDeltaUI : MonoBehaviour
    {
        const float EnterTime = .6f;
        const float ExitTime = .3875f;
        const float WaveTime = 1.15f;
        const float FrameGap = 12f;
        const float EnterOffset = 16f;
        const float WaveExpansion = .26f;
        static readonly Color32 Emerald = new(0x13, 0xA6, 0x75, 255);
        static readonly Color32 Carmine = new(0xA3, 0x14, 0x39, 255);

        WorldState.Stats stat;
        TextMeshProUGUI label, echo;
        float elapsed, startAlpha, startY, restingY;
        bool leaving, pulse;

        internal void Initialize(WorldState.Stats id, TextMeshProUGUI template)
        {
            stat = id;
            echo = CreateText("Cost wave", template);
            echo.faceColor = new Color32(255, 255, 255, 0);
            echo.outlineColor = Carmine;
            echo.outlineWidth = .13f;
            var glow = echo.fontMaterial;
            glow.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            glow.SetColor(ShaderUtilities.ID_UnderlayColor, Carmine);
            glow.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .75f);
            echo.UpdateMeshPadding();
            label = CreateText("Choice delta", template);
            // Reserve space below the frame even at the highest point and maximum wave scale.
            restingY = -FrameGap - EnterOffset - label.rectTransform.rect.height * .5f * (1f + WaveExpansion);
            label.outlineColor = new Color32(12, 7, 5, 255);
            label.outlineWidth = .19f;
            Hide(true);
        }

        TextMeshProUGUI CreateText(string title, TextMeshProUGUI template)
        {
            var obj = new GameObject(title, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.layer = gameObject.layer;
            var text = obj.GetComponent<TextMeshProUGUI>();
            var rect = text.rectTransform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(5f, 1f) * template.fontSize;
            text.font = template.font;
            text.fontSize = template.fontSize * .78f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        internal void Show(Choice choice, bool available)
        {
            int delta = 0;
            foreach (var effect in choice.effects)
                if (effect.type == CardEffectType.ModifyStat && effect.stat == stat)
                    delta += effect.value;

            if (delta == 0)
            {
                Hide(true);
                return;
            }

            leaving = false;
            pulse = !available && delta < 0;
            elapsed = 0;
            label.text = delta.ToString("+0;-0;0");
            label.color = delta > 0 ? Emerald : Carmine;
            label.enabled = true;
            echo.enabled = pulse;
            if (pulse) echo.text = label.text;
            enabled = true;
            Draw(0, restingY + EnterOffset);
        }

        internal void Hide(bool immediate)
        {
            if (immediate)
            {
                enabled = label.enabled = echo.enabled = false;
                return;
            }
            if (!label.enabled || leaving) return;
            enabled = true;
            leaving = true;
            startAlpha = label.alpha;
            startY = label.rectTransform.anchoredPosition.y;
            elapsed = 0;
            echo.enabled = false;
        }

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            if (leaving)
            {
                float t = Mathf.Clamp01(elapsed / ExitTime);
                Draw(startAlpha * (1 - t * t), Mathf.Lerp(startY, restingY + 12f, t * t));
                if (t >= 1) Hide(true);
                return;
            }

            float progress = Mathf.Clamp01(elapsed / EnterTime);
            float ease = 1 - (1 - progress) * (1 - progress);
            Draw(ease, restingY + EnterOffset * (1 - ease));
            if (!pulse && progress >= 1) enabled = false;
            if (pulse)
            {
                float t = Mathf.SmoothStep(0, 1, Mathf.Repeat(elapsed, WaveTime) / WaveTime);
                echo.rectTransform.localScale = Vector3.one * (1 + WaveExpansion * t);
                echo.alpha = ease * Mathf.Clamp01(Mathf.Min(t, 1 - t) * 4f)
                    * Mathf.Lerp(1, .86f, (t - .5f) * 4f);
            }
        }

        void Draw(float alpha, float y)
        {
            label.alpha = alpha;
            label.rectTransform.anchoredPosition = new Vector2(0, y);
            if (echo.enabled) echo.rectTransform.anchoredPosition = label.rectTransform.anchoredPosition;
        }
    }
}

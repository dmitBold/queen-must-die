using System;
using System.Collections;
using UnityEngine;
using UnityEngine.VFX;

namespace NightCycle
{
    /// <summary>
    /// Постепенное появление призрака при включении объекта: сначала разгораются глаза, затем проявляются тело
    /// и его туман. На время проявления тело рисуется прозрачными копиями материалов, потом возвращаются
    /// исходные непрозрачные. Prewarm у систем тумана призрака должен быть выключен, иначе туман возникнет сразу.
    /// </summary>
    public class GhostReveal : MonoBehaviour
    {
        private const string EyesSizeProperty = "sizemult";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Serializable]
        private struct FadeRenderer
        {
            [Tooltip("Рендерер тела с одним непрозрачным материалом")]
            public Renderer Renderer;
            [Tooltip("Прозрачная копия его материала (Surface Type: Transparent)")]
            public Material FadeMaterial;
        }

        /// <summary>Эффект глаз; его exposed-параметр sizemult растёт от нуля до исходного значения.</summary>
        [SerializeField] private VisualEffect _eyes;

        /// <summary>Тело призрака и прозрачные копии его материалов.</summary>
        [SerializeField] private FadeRenderer[] _body;

        /// <summary>Длительность разгорания глаз, сек.</summary>
        [SerializeField, Min(0f)] private float _eyesTime = 1.5f;

        /// <summary>Пауза между глазами и телом, сек.</summary>
        [SerializeField, Min(0f)] private float _bodyDelay = 0.5f;

        /// <summary>Длительность проявления тела и тумана, сек.</summary>
        [SerializeField, Min(0f)] private float _bodyTime = 3f;

        private MaterialPropertyBlock _block;
        private Material[] _opaqueMaterials;
        private ParticleSystem[] _fog;
        private float[] _fogRates;
        private float _eyesSize;
        private bool _revealed;

        private void Awake()
        {
            foreach (FadeRenderer part in _body)
            {
                if (part.Renderer != null && part.FadeMaterial != null) continue;
                Debug.LogError($"{nameof(GhostReveal)}: у тела не назначены рендерер или прозрачный материал на объекте {name}.", this);
                enabled = false;
                return;
            }

            _block = new MaterialPropertyBlock();
            _opaqueMaterials = new Material[_body.Length];
            for (int i = 0; i < _body.Length; i++) _opaqueMaterials[i] = _body[i].Renderer.sharedMaterial;

            _fog = GetComponentsInChildren<ParticleSystem>(true);
            _fogRates = new float[_fog.Length];
            for (int i = 0; i < _fog.Length; i++) _fogRates[i] = _fog[i].emission.rateOverTimeMultiplier;

            if (_eyes != null) _eyesSize = _eyes.GetFloat(EyesSizeProperty);
        }

        private void OnEnable()
        {
            if (!_revealed) StartCoroutine(RevealRoutine());
        }

        private IEnumerator RevealRoutine()
        {
            SetEyes(0f);
            for (int i = 0; i < _body.Length; i++) _body[i].Renderer.sharedMaterial = _body[i].FadeMaterial;
            SetBody(0f);

            yield return Animate(_eyesTime, SetEyes);
            yield return new WaitForSeconds(_bodyDelay);
            yield return Animate(_bodyTime, SetBody);

            for (int i = 0; i < _body.Length; i++)
            {
                _body[i].Renderer.SetPropertyBlock(null);
                _body[i].Renderer.sharedMaterial = _opaqueMaterials[i];
            }
            _revealed = true;
        }

        private static IEnumerator Animate(float duration, Action<float> apply)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                apply(t / duration);
                yield return null;
            }
            apply(1f);
        }

        private void SetEyes(float amount)
        {
            if (_eyes != null) _eyes.SetFloat(EyesSizeProperty, _eyesSize * amount);
        }

        private void SetBody(float amount)
        {
            foreach (FadeRenderer part in _body)
            {
                Color color = part.FadeMaterial.GetColor(BaseColorId);
                color.a *= amount;
                part.Renderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                part.Renderer.SetPropertyBlock(_block);
            }

            for (int i = 0; i < _fog.Length; i++)
            {
                var emission = _fog[i].emission;
                emission.rateOverTimeMultiplier = _fogRates[i] * amount;
            }
        }
    }
}

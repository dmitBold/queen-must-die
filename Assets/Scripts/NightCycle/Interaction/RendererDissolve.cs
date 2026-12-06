using System.Collections;
using UnityEngine;

namespace NightCycle
{
    /// <summary>
    /// Растворяет меш с материалом на шейдере QMD/BalustradeDissolve.
    /// Объект и его коллайдер не выключает: это делает тот, кто вызвал растворение, по его окончании.
    /// </summary>
    public class RendererDissolve : MonoBehaviour
    {
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        [SerializeField] private Renderer _renderer;
        [Tooltip("Длительность растворения, сек. Для балюстрады равна Delay у Interactable руны")]
        [SerializeField] private float _duration = 4f;
        /// <summary>
        /// Материалы на шейдере растворения, которые ставятся на меш в начале растворения, по слотам материалов.
        /// Пусто — меш уже стоит с таким материалом (как балюстрада).
        /// </summary>
        [SerializeField] private Material[] _dissolveMaterials;

        private MaterialPropertyBlock _block;

        /// <summary>Запускает растворение от целого объекта до полного исчезновения.</summary>
        public void Dissolve()
        {
            // При пропуске катсцены сигнал может прийти, когда объект уже выключен: растворять нечего.
            if (!isActiveAndEnabled) return;
            _block ??= new MaterialPropertyBlock();
            // Подмена только на время растворения: шейдер растворения выглядит чуть иначе обычного материала персонажа.
            if (_dissolveMaterials != null && _dissolveMaterials.Length > 0)
                _renderer.sharedMaterials = _dissolveMaterials;
            StartCoroutine(DissolveRoutine());
        }

        private IEnumerator DissolveRoutine()
        {
            for (float t = 0f; t < _duration; t += Time.deltaTime)
            {
                ApplyDissolve(t / _duration);
                yield return null;
            }
            ApplyDissolve(1f);
        }

        private void ApplyDissolve(float value)
        {
            _renderer.GetPropertyBlock(_block);
            _block.SetFloat(DissolveId, value);
            _renderer.SetPropertyBlock(_block);
        }
    }
}

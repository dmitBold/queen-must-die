using System.Collections.Generic;
using Cards;
using Core;
using UI;
using UnityEngine;

namespace Choices
{
    public class ChoiceImpactUI : MonoBehaviour
    {
        public enum ImpactVisualMode
        {
            IconOnly,
            ScaleOnly,
            IconAndScale
        }

        [SerializeField] ImpactVisualMode visualMode;
        [SerializeField] List<ImpactIcon> icons;
        [SerializeField] WorldState worldState;

        /// <summary>
        /// Показывать ли при наведении на выбор иконки влияния под статами. Временно выключено автором; включить галочкой, чтобы вернуть.
        /// </summary>
        [SerializeField] private bool _isPreviewEnabled = false;


        private readonly List<ResourceDeltaUI> resources = new();
        private Choice current;

        void BindResources()
        {
            foreach (var stat in FindObjectsByType<StatUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (stat.gameObject.scene != gameObject.scene || !stat.TryGetResource(out var id, out var counter))
                    continue;

                var preview = stat.gameObject.AddComponent<ResourceDeltaUI>();
                preview.Initialize(id, counter.Template);
                resources.Add(preview);
            }
        }

        public void Show(Choice choice, bool available)
        {
            current = choice;
            if (resources.Count == 0) BindResources();
            foreach (var preview in resources)
                preview.Show(choice, available);

            foreach (var icon in icons)
                icon.HideImmediate();

            if (!_isPreviewEnabled || !available)
                return;

            foreach (var effect in choice.effects)
            {
                if (effect.type != CardEffectType.ModifyStat)
                    continue;

                if (worldState.IsStatLocked(effect.stat))
                    continue;   

                ImpactIcon icon = GetIcon(effect.stat);
                if (icon == null)
                    continue;

                icon.Setup(effect.value, visualMode);
                icon.Show();
            }
        }

        public void Hide()
        {
            current = null;
            foreach (var preview in resources)
                if (preview != null) preview.Hide(true);
            foreach (var icon in icons)
                //icon.Hide();
                icon.HideImmediate();
        }

        public void HideAnimated(Choice choice)
        {
            if (current != choice) return;
            current = null;
            foreach (var preview in resources)
                preview.Hide(false);
            foreach (var icon in icons)
                icon.Hide();
            //icon.HideImmediate();
        }

        ImpactIcon GetIcon(WorldState.Stats stat)
        {
            foreach (var icon in icons)
            {
                if (icon.Stat == stat)
                    return icon;
            }
            return null;
        }
    }
}

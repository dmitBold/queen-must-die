using Core;
using UnityEngine;
using Zenject;

namespace NightCycle
{
    public sealed class GolemCorpseDialogueGroup : MonoBehaviour
    {
        private const string CompletedFlag = "dialogue:deadGolems:completed";

        [SerializeField] private Interactable[] corpses;
        [Inject] private WorldState _worldState;

        private void Start()
        {
            if (_worldState.HasFlag(CompletedFlag))
                DisableInspections();
        }

        public void OnDialogueCompleted()
        {
            _worldState.AddFlag(CompletedFlag);
            DisableInspections();
        }

        private void DisableInspections()
        {
            foreach (var corpse in corpses)
            {
                corpse.DisableOutline();
                corpse.enabled = false;
            }
        }
    }
}

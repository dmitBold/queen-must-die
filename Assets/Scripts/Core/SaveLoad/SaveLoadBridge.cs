using UnityEngine;
using Zenject;

namespace NightCycle
{
    public class SaveLoadBridge : MonoBehaviour
    {
        private SaveManager _saveManager;

        [Inject]
        public void Construct(SaveManager saveManager)
        {
            _saveManager = saveManager;
        }

        public void TriggerSave()
        {
            _saveManager.SaveGame();
        }

        public void TriggerLoad()
        {
            _saveManager.LoadGame();
        }
    }
}
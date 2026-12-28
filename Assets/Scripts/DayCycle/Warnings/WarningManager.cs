using Cards;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Core
{
    public class WarningManager : MonoBehaviour
    {
        [Header("Config")]
        public WarningConfig config;
        private WorldState worldState;

        [Inject]
        public void Constructor(WorldState state)
        {
            this.worldState = state;
        }

        // ������� ����
        private Queue<CardData> warningQueue = new Queue<CardData>();

        void Start()
        {
            worldState.OnStatBecameCritical += HandleCriticalStat;
        }

        void OnDestroy()
        {
            if (worldState != null)
                worldState.OnStatBecameCritical -= HandleCriticalStat;
        }

        void HandleCriticalStat(WorldState.Stats stat)
        {
            CardData card = config.GetCardForStat(stat);

            if (card != null)
            {
                warningQueue.Enqueue(card);
            }
            else
            {
                Debug.LogWarning($"No warning card found for stat: {stat}");
            }
        }

        public IEnumerable<CardData> Pending => warningQueue;
        public void Restore(IEnumerable<CardData> cards) => warningQueue = new Queue<CardData>(cards);

        public bool HasPendingWarnings()
        {
            return warningQueue.Count > 0;
        }

        public CardData GetNextWarning()
        {
            if (warningQueue.Count > 0)
                return warningQueue.Dequeue();

            return null;
        }
    }
}
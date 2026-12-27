using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core
{
    public class WorldState : MonoBehaviour
    {   
        public enum Stats { 
            WealthStat, 
            SnakeStat,
            WaspStat,
            SpiderStat,
            PeopleStat,
            OrderStat
        }

        [System.Serializable]
        public struct WorldStateSaveData
        {
            public List<string> flags;
            public CaveEyeState caveEye;

            public int Wealth, Snakes, Wasps, Spiders, Order, People;
            public int CriticaltWealth, CriticalSnakes, CriticalSpiders, CriticalWasps, CriticalOrder, CriticalPeople;
            public bool IsWealthCritical, IsSnakesCritical, IsSpidersCritical, IsWaspsCritical, IsOrderCritical, IsPeopleCritical;

            public int WeeksPassed;
            public List<Stats> lockedStats;
        }

        public WorldStateSaveData GetSaveData()
        {
            return new WorldStateSaveData
            {
                flags = new List<string>(flags),
                caveEye = this.caveEye,

                Wealth = this.Wealth,
                Snakes = this.Snakes,
                Wasps = this.Wasps,
                Spiders = this.Spiders,
                Order = this.Order,
                People = this.People,

                CriticaltWealth = this.CriticaltWealth,
                CriticalSnakes = this.CriticalSnakes,
                CriticalSpiders = this.CriticalSpiders,
                CriticalWasps = this.CriticalWasps,
                CriticalOrder = this.CriticalOrder,
                CriticalPeople = this.CriticalPeople,

                IsWealthCritical = this.IsWealthCritical,
                IsSnakesCritical = this.IsSnakesCritical,
                IsSpidersCritical = this.IsSpidersCritical,
                IsWaspsCritical = this.IsWaspsCritical,
                IsOrderCritical = this.IsOrderCritical,
                IsPeopleCritical = this.IsPeopleCritical,

                WeeksPassed = this.WeeksPassed,

                lockedStats = new List<Stats>(locked_stats)
            };
        }

        public void LoadSaveData(WorldStateSaveData data)
        {
            caveEye = data.caveEye;
            flags = new HashSet<string>(data.flags ?? new List<string>());

            Wealth = data.Wealth; Snakes = data.Snakes; Wasps = data.Wasps; Spiders = data.Spiders; Order = data.Order; People = data.People;

            CriticaltWealth = data.CriticaltWealth; CriticalSnakes = data.CriticalSnakes; CriticalSpiders = data.CriticalSpiders;
            CriticalWasps = data.CriticalWasps; CriticalOrder = data.CriticalOrder; CriticalPeople = data.CriticalPeople;

            IsWealthCritical = data.IsWealthCritical; IsSnakesCritical = data.IsSnakesCritical; IsSpidersCritical = data.IsSpidersCritical;
            IsWaspsCritical = data.IsWaspsCritical; IsOrderCritical = data.IsOrderCritical; IsPeopleCritical = data.IsPeopleCritical;

            WeeksPassed = data.WeeksPassed;

            locked_stats = new HashSet<Stats>(data.lockedStats ?? new List<Stats>());

            // Оповещаем интерфейс и другие системы об обновлении статов
            foreach (Stats stat in System.Enum.GetValues(typeof(Stats)))
            {
                OnStatChanged?.Invoke(stat);
                if (IsStatLocked(stat)) OnStatLocked?.Invoke(stat);
            }
        }

        [Serializable]
        public struct CaveEyeState
        {
            public bool triggered, placed, relocating;
            public float remaining, dissolve;
            public Vector3 position;
        }

        [NonSerialized] public CaveEyeState caveEye;
        public HashSet<string> flags = new HashSet<string>();

        // Казна и армия — расходуемые ресурсы с другой шкалой, чем у народов: старт 1000, без верхней границы.
        private const int RaceStatMax = 100;

        [SerializeField] int Wealth = 1000;
        [SerializeField] int Snakes = 50;
        [SerializeField] int Wasps = 50;
        [SerializeField] int Spiders = 50;
        [SerializeField] int Order = 1000;
        [SerializeField] int People = 50;


        /*public bool OpenVault_Wealth = false;
    public bool OpenVault_Faith = false;
    public bool OpenVault_Order = false;
    public bool OpenVault_People = false;*/

        public int CriticaltWealth = 0;
        public int CriticalSnakes = 0;
        public int CriticalSpiders = 0;
        public int CriticalWasps = 0;
        public int CriticalOrder = 0;
        public int CriticalPeople = 0;

        public bool IsWealthCritical = false;
        public bool IsSnakesCritical = false;
        public bool IsSpidersCritical = false;
        public bool IsWaspsCritical = false;
        public bool IsOrderCritical = false;
        public bool IsPeopleCritical = false;

        public int WeeksPassed = 0;
        //public int VaultOpenCount = 0;

        public event Action<Stats> OnStatChanged;
        public event Action<Stats> OnStatBecameCritical;

        HashSet<Stats> locked_stats = new();
        public event Action<Stats> OnStatLocked;

        public void LockStat(Stats stat)
        {
            if(locked_stats.Contains(stat)) return;

            locked_stats.Add(stat);
            SetStatToZero(stat);
            OnStatLocked?.Invoke(stat);
        }


        void SetStatToZero(Stats stat)
        {
            switch (stat)
            {
                case Stats.WealthStat: Wealth = 0; break;
                case Stats.SnakeStat: Snakes = 0; break;
                case Stats.OrderStat: Order = 0; break;
                case Stats.PeopleStat: People = 0; break;
                case Stats.SpiderStat: Spiders = 0; break;
                case Stats.WaspStat: Wasps = 0; break;
            }

            OnStatChanged?.Invoke(stat);
        }

        public bool IsStatLocked(Stats stat)
        {
            return locked_stats.Contains(stat);
        }


        public void ApplyToStat(int value, Stats stat)
        {
            if(locked_stats.Contains((Stats)stat)) return;
            switch (stat)
            {
                case Stats.WealthStat:
                    Wealth += value;
                    Wealth = Mathf.Max(Wealth, 0);
                    break;
                case Stats.SnakeStat:
                    Snakes += value;
                    Snakes = Mathf.Clamp(Snakes, 0, RaceStatMax);
                    break;
                case Stats.SpiderStat:
                    Spiders += value;
                    Spiders = Mathf.Clamp(Spiders, 0, RaceStatMax);
                    break;
                case Stats.WaspStat:
                    Wasps += value;
                    Wasps = Mathf.Clamp(Wasps, 0, RaceStatMax);
                    break;
                case Stats.OrderStat:
                    Order += value;
                    Order = Mathf.Max(Order, 0);
                    break;
                case Stats.PeopleStat:
                    People += value;
                    People = Mathf.Clamp(People, 0, RaceStatMax);
                    break;
            }
            OnStatChanged?.Invoke(stat);
            CheckCriticalState();

        }

        void CheckCriticalState()
        {
            if (Wealth == 0)
            {
                if (!IsWealthCritical)
                {
                    CriticaltWealth += 1;
                    IsWealthCritical = true;
                    if (CriticaltWealth >= 2)
                        LockStat(Stats.WealthStat);
                    OnStatBecameCritical?.Invoke(Stats.WealthStat);
                }
            }
            else { IsWealthCritical = false; }
            if (Snakes == 0)
            {
                if (!IsSnakesCritical)
                {
                    CriticalSnakes += 1;
                    IsSnakesCritical = true;
                    if (CriticalSnakes >= 2)
                        LockStat(Stats.SnakeStat);
                    OnStatBecameCritical?.Invoke(Stats.SnakeStat);
                }
            }
            else { IsSnakesCritical = false; }
            if (Spiders == 0)
            {
                if (!IsSpidersCritical)
                {
                    CriticalSpiders += 1;
                    IsSpidersCritical = true;
                    if (CriticalSpiders >= 2)
                        LockStat(Stats.SpiderStat);
                    OnStatBecameCritical?.Invoke(Stats.SpiderStat);
                }
            }
            else { IsSpidersCritical = false; }
            if (Wasps == 0)
            {
                if (!IsWaspsCritical)
                {
                    CriticalWasps += 1;
                    IsWaspsCritical = true;
                    if (CriticalWasps >= 2)
                        LockStat(Stats.WaspStat);
                    OnStatBecameCritical?.Invoke(Stats.WaspStat);
                }
            }
            else { IsWaspsCritical = false; }
            if (Order == 0)
            {
                if (!IsOrderCritical)
                {
                    CriticalOrder += 1;
                    IsOrderCritical = true;
                    if (CriticalOrder >= 2)
                        LockStat(Stats.OrderStat);
                    OnStatBecameCritical?.Invoke(Stats.OrderStat);
                }
            }
            else { IsOrderCritical = false; }
            if (People == 0)
            {
                if (!IsPeopleCritical)
                {
                    CriticalPeople += 1;
                    IsPeopleCritical = true;
                    if (CriticalPeople >= 2)
                        LockStat(Stats.PeopleStat);
                    OnStatBecameCritical?.Invoke(Stats.PeopleStat);
                }
            }
            else { IsPeopleCritical = false; }

        }

        /// <summary>
        /// Казна и армия — расходуемые ресурсы: без верхней границы, их нельзя потратить в минус, Глаз их не штрафует.
        /// </summary>
        public static bool IsResourceStat(Stats stat)
        {
            return stat == Stats.WealthStat || stat == Stats.OrderStat;
        }

        public int GetStatValue(Stats stat)
        {
            switch (stat)
            {
                case Stats.WealthStat:
                    return Wealth;
                case Stats.SnakeStat:
                    return Snakes;
                case Stats.SpiderStat:
                    return Spiders;
                case Stats.WaspStat:
                    return Wasps;
                case Stats.OrderStat:
                    return Order;
                case Stats.PeopleStat:
                    return People;
                default:
                    return -1;
            }
        }
    
        public void AddFlag(string flag)
        {
            flags.Add(flag);
        }

        public void RemoveFlag(string flag) 
        { 
            flags.Remove(flag); 
        }

        public bool HasFlag(string flag)
        {
            return flags.Contains(flag);
        }

        public void ApplyEyePenalty()
        {
            //Stats eye_stat = (Stats)UnityEngine.Random.Range(0, System.Enum.GetValues(typeof(Stats)).Length);

            List<Stats> availableStats = new List<Stats>();

            foreach (Stats stat in System.Enum.GetValues(typeof(Stats)))
            {
                // Глаз штрафует только столпы рас, казну и армию не трогает.
                if (!IsResourceStat(stat) && GetStatValue(stat) > 0 && !IsStatLocked(stat))
                {
                    availableStats.Add(stat);
                }
            }

            if (availableStats.Count == 0)
                return; // ��� GameOver / ������ �� ������

            Stats eye_stat = availableStats[UnityEngine.Random.Range(0, availableStats.Count)];

            //Stats eye_stat = eye_stats[UnityEngine.Random.Range(0, eye_stats.Count)];
            //if (stat == null)
            //  return;

            //Stats stat = availableStats[UnityEngine.Random.Range(0, availableStats.Count)];

            ApplyToStat(-30, eye_stat);
        }
    }
}
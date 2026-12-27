using Choices;
using Core;
using Dialogue;
using Inventory;
using System.Linq;
using UnityEngine;
using Zenject;

namespace Cards
{
    public class CardManager : MonoBehaviour
    {
        //private WorldState worldState;
        private CardData currData;
        //private bool wait_for_choice;
        //test
        public bool wait_for_choice;
        //test

        public System.Action OnCardResolved;
        public event System.Action<Visitors.VisitorEmotion> ReactionStarted;
        public DialogueController dialogue;

        //test
        private InventoryManager inventory;
        private QuestManager questManager;
        [SerializeField] private DayNoteManager noteInventory;

        [SerializeField] private WorldState worldStateManual;   // ручное назначение
        [InjectOptional] private WorldState worldStateInjected; // инжект из контекста

        private WorldState worldState =>
            worldStateManual != null ? worldStateManual : worldStateInjected;

        [Inject]
        public void Constructor(InventoryManager inventoryManager, QuestManager _questManager/*, WorldState state*/)
        {
            this.questManager = _questManager;
            this.inventory = inventoryManager;
            //this.worldState = state;
        }
        public System.Action OnAnyChoiceResolved;


        //test
        public enum ChoiceAvailability
        {
            Available,
            LockedStat,
            MissingFlag,
            CustomBlocked,
            NotEnoughResources
        }

        public void ShowCard(CardData card)
        {
            currData = card;
            wait_for_choice = true;
            //Debug.Log(card.CardText);
            //Debug.Log(card.LeftChoice.text + " | " +  card.RightChoice.text);
        }

        void ApplyChoice(Choice choice)
        {
            //Debug.Log("CHOICECHOICECHOICE");
            foreach (var effect in choice.effects)
            {
                switch (effect.type)
                {
                    case CardEffectType.LockStat:
                        //worldState.ApplyToStat(-100, effect.stat);
                        worldState.LockStat(effect.stat);
                        break;

                    case CardEffectType.ModifyStat:
                        worldState.ApplyToStat(effect.value, effect.stat);
                        break;
                }
            }

            foreach (var flag in choice.addFlags)
            {
                worldState.AddFlag(flag);
            }

            foreach (var flag in choice.removeFlags)
            {
                worldState.RemoveFlag(flag);
            }
        }

        /*public void ResolveChoice(Choice choice) {

        if (!wait_for_choice) return;

        wait_for_choice = false;
        ApplyChoice(choice);
        OnCardResolved?.Invoke();



    }*/

        public void ResolveChoice(Choice choice)
        {
            
            if (!wait_for_choice) return;
            //Debug.Log("CHOICECHOICECHOICE");
            //test  test    test

            //if(CanChoose(choice) != ChoiceAvailability.Available)
            //{
            //return;
            //}

            //test


            wait_for_choice = false;
            ApplyChoice(choice);

            if (choice.requiredItem != null && choice.consumeRequiredItem)
            {
                inventory.RemoveItem(choice.requiredItem);
            }

            //test
            GrantChoiceRewards(choice, currData);

            Respond(choice.reactionText, choice.emotion);

            //test
            OnAnyChoiceResolved?.Invoke();
        }

        public void ResolveIntermediateChoice(Choice choice, CardData card)
        {
            ApplyChoice(choice);

            if (choice.requiredItem != null && choice.consumeRequiredItem)
            {
                inventory.RemoveItem(choice.requiredItem);
            }

            GrantChoiceRewards(choice, card);
        }

        void Respond(string[] lines, Visitors.VisitorEmotion emotion)
        {
            if (lines == null || !lines.Any(line => !string.IsNullOrWhiteSpace(line)))
            {
                EndCard();
                return;
            }

            if (emotion != Visitors.VisitorEmotion.None)
                ReactionStarted?.Invoke(emotion);
            dialogue.ShowReaction(lines, EndCard);
        }

        void EndCard()
        {
            OnCardResolved?.Invoke();
        }
        //

        void Start()
        {
        
        }

        /*void Update()
    {
        if (!wait_for_choice) return;

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            ResolveChoice(currData.LeftChoice);
        }
        if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            ResolveChoice(currData.RightChoice);
        }
    }*/

        public bool CanApplyItem(ItemData item)
        {
            if (!wait_for_choice) return false;
            if (currData == null) return false;

            return currData.GetReactionForItem(item) != null;
        }

        /*public void ApplyItem(ItemData item)
    {
        if (!wait_for_choice) return;

        ItemReaction reaction = currData.GetReactionForItem(item);
        if (reaction == null) return;

        wait_for_choice = false;

        ApplyItemReaction(reaction);

        if (!string.IsNullOrEmpty(reaction.reactionText))
        {
            dialogue.ShowReaction(reaction.reactionText, EndCard);
        }
        else
        {
            EndCard();
        }
    }*/

        public bool ApplyItem(ItemData item)
        {
            if (!wait_for_choice) return false;

            ItemReaction reaction = currData.GetReactionForItem(item);
            if (reaction == null) return false;

            wait_for_choice = false;

            ApplyItemReaction(reaction);

            Respond(reaction.reactionText, reaction.emotion);
            OnAnyChoiceResolved?.Invoke();
            return true;
        }

        void ApplyItemReaction(ItemReaction reaction)
        {
            foreach (var effect in reaction.effects)
            {
                switch (effect.type)
                {
                    case CardEffectType.LockStat:
                        worldState.LockStat(effect.stat);
                        break;

                    case CardEffectType.ModifyStat:
                        worldState.ApplyToStat(effect.value, effect.stat);
                        break;
                }
            }

            foreach (var flag in reaction.addFlags)
            {
                worldState.AddFlag(flag);
            }

            foreach (var flag in reaction.removeFlags)
            {
                worldState.RemoveFlag(flag);
            }
        }

        //test
        public void SkipCard()
        {
            if (!wait_for_choice)
                return;

            wait_for_choice = false;

            //TEST TEST TEST
            if (currData.BlockedFlags.Count > 0)
            {
                worldState.AddFlag(currData.BlockedFlags[0]);
            }
            //TEST TEST TEST

            worldState.ApplyEyePenalty();

            EndCard();
        }

        //test
        public ChoiceAvailability CanChoose(Choice choice)
        {
            if (choice.requiredItem != null && !inventory.HasItem(choice.requiredItem))
            {
                return ChoiceAvailability.CustomBlocked;
            }

            if (choice.requiredFlags != null && choice.requiredFlags.Any(flag => !worldState.HasFlag(flag)))
            {
                return ChoiceAvailability.MissingFlag;
            }

            foreach (var effect in choice.effects)
            {
                if (effect.type == CardEffectType.ModifyStat)
                {
                    if (effect.value < 0 && worldState.IsStatLocked(effect.stat))
                    {
                        return ChoiceAvailability.LockedStat;
                    }

                    if (effect.value < 0 && IsSpendableStat(effect.stat) && worldState.GetStatValue(effect.stat) < -effect.value)
                    {
                        return ChoiceAvailability.NotEnoughResources;
                    }
                }
            }
            return ChoiceAvailability.Available;
        }

        // Казна и армия — ресурсы, которые тратятся: выбор дороже остатка недоступен.
        // Поддержку народов можно ронять до нуля, это ведёт к восстанию, а не к блокировке выбора.
        private static bool IsSpendableStat(WorldState.Stats stat)
        {
            return WorldState.IsResourceStat(stat);
        }

        //test
        public void SetCurrData(CardData card)
        {
            currData = card;
        }

        // ---- Rewards (card pages and choices) ----
        // Grant status is stored as a WorldState flag, so it is saved by the existing SaveData.
        private const string RewardFlagPrefix = "reward:";

        // Grants the reward bound to a card page. Any index is safe: missing or empty rewards do nothing.
        public void GrantPageReward(CardData card, int pageIndex)
        {
            if (card == null || !card.TryGetPageReward(pageIndex, out CardPageReward reward)) return;

            string key = reward.SaveGrantStatus ? RewardFlagPrefix + card.name + ":page:" + pageIndex : null;
            if (IsRewardGranted(key)) return;

            GrantRewards(reward.Item, reward.Amount, reward.Quest, reward.Note);
            MarkRewardGranted(key);
        }

        private void GrantChoiceRewards(Choice choice, CardData card)
        {
            if (choice.rewardItem == null && choice.quest == null && choice.rewardNote == null) return;

            string key = choice.saveGrantStatus ? BuildChoiceRewardKey(choice, card) : null;
            if (IsRewardGranted(key)) return;

            GrantRewards(choice.rewardItem, choice.rewardAmount, choice.quest, choice.rewardNote);
            MarkRewardGranted(key);
        }

        private void GrantRewards(ItemData item, int amount, Quest quest, DayNoteData note)
        {
            if (item != null)
            {
                inventory.AddItem(item, amount);
            }

            if (quest != null)
            {
                questManager.AddQuest(quest);
            }

            if (note != null)
            {
                if (noteInventory == null)
                {
                    Debug.LogWarning("CardManager: noteInventory is not assigned, note reward skipped");
                }
                else if (!noteInventory.HasNote(note))
                {
                    noteInventory.AddNote(note);
                }
            }
        }

        private bool IsRewardGranted(string key)
        {
            return key != null && worldState != null && worldState.HasFlag(key);
        }

        private void MarkRewardGranted(string key)
        {
            if (key != null && worldState != null)
            {
                worldState.AddFlag(key);
            }
        }

        // Key is derived from the asset name and the choice slot, e.g. reward:CardName:left, reward:CardName:inter0:right
        private static string BuildChoiceRewardKey(Choice choice, CardData card)
        {
            if (card == null) return null;

            string prefix = RewardFlagPrefix + card.name + ":";

            if (ReferenceEquals(choice, card.LeftChoice)) return prefix + "left";
            if (ReferenceEquals(choice, card.RightChoice)) return prefix + "right";

            if (card.intermediateChoices != null)
            {
                for (int i = 0; i < card.intermediateChoices.Count; i++)
                {
                    var inter = card.intermediateChoices[i];
                    if (inter == null) continue;

                    if (ReferenceEquals(choice, inter.leftChoice)) return prefix + "inter" + i + ":left";
                    if (ReferenceEquals(choice, inter.rightChoice)) return prefix + "inter" + i + ":right";
                }
            }

            return null;
        }
        //test

    }
}

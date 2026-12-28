using System.Collections.Generic;
using Core;
using Inventory;
using UnityEngine;
using Visitors;

namespace Cards
{
    public enum CardEffectType
    {
        ModifyStat,
        LockStat
    }

    [System.Serializable]
    public class Effect
    {
        public CardEffectType type;
        public WorldState.Stats stat;
        public int value;
    }

    [System.Serializable]
    public class Choice
    {
        public string next;
        public string rewardId;
        public string text;
        public List<Effect> effects = new();
        public List<string> addFlags = new();
        public string addFlagsIf;
        public List<string> removeFlags = new();

        //[TextArea]
        //public string reactionText;
        [TextArea(3, 5)]
        public string[] reactionText;
        [InspectorName("Эмоция при ответной реплике")]
        public VisitorEmotion emotion;

        //test
        public ItemData rewardItem;
        public Quest quest;
        public DayNoteData rewardNote;
        public int rewardAmount = 1;

        [Tooltip("Если задан, выбор недоступен без этого предмета в инвентаре")]
        public ItemData requiredItem;
        [Tooltip("Забрать требуемый предмет из инвентаря при выборе")]
        public bool consumeRequiredItem = true;

        [Tooltip("Выбор недоступен, пока в WorldState нет всех этих флагов")]
        public List<string> requiredFlags = new();

        [Tooltip("Если включено, факт выдачи наград этого выбора сохраняется (флаг в WorldState) и они выдаются один раз за всю игру. " +
                 "Если выключено, награды выдаются при каждом выборе, как раньше. Требуемый предмет списывается в любом случае.")]
        public bool saveGrantStatus = false;
    }

//testtesttest
    [System.Serializable]
    public class ItemReaction
    {
        public ItemData item;

        public List<Effect> effects = new();
        public List<string> addFlags = new();
        public List<string> removeFlags = new();

        [TextArea(3, 5)]
        public string[] reactionText;
        [InspectorName("Эмоция при ответной реплике")]
        public VisitorEmotion emotion;
    }

    [System.Serializable]
    public class DialogueLine
    {
        public string rewardId = System.Guid.NewGuid().ToString("N");
        [TextArea] public string text;
        public VisitorEmotion emotion;
        public CardPageReward reward = new();
    }

    [System.Serializable]
    public class DialogueNode
    {
        public string id = System.Guid.NewGuid().ToString("N");
        public Vector2 position;
        public List<DialogueLine> lines = new() { new DialogueLine() };
        public Choice left = new() { rewardId = System.Guid.NewGuid().ToString("N") };
        public Choice right = new() { rewardId = System.Guid.NewGuid().ToString("N") };
        public bool HasContinuation => !string.IsNullOrEmpty(left.next) || !string.IsNullOrEmpty(right.next);
    }

    [CreateAssetMenu(fileName = "CardData", menuName = "Scriptable Objects/CardData")]
    public class CardData : ScriptableObject
    {
        public string Card_name;
        [HideInInspector] public List<DialogueNode> nodes = new() { new DialogueNode() };
        public DialogueNode FindNode(string id) => nodes.Find(n => n.id == id);

        public List<string> RequiredFlags;
        public List<string> BlockedFlags;
        public int MinWeek;
        public int MaxWeek;
        public int weight;

        public int cooldown;

        public VisitorData visitor;

        //test
        public List<ItemReaction> itemReactions;


        //test

        //test
        public bool IsMandatory;
        public bool IsRandom;
        //test

        public ItemReaction GetReactionForItem(ItemData item)
        {
            foreach (var reaction in itemReactions)
            {
                if (reaction.item == item)
                    return reaction;
            }
            return null;
        }
    }
}
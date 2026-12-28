using Cards;
using Choices;
using Dialogue;
using Inventory;
using NightCycle;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using Visitors;
using Zenject;
using static Cards.CardManager;

namespace Core
{
    [System.Serializable]
    public class AudienceProgress
    {
        public string card, node;
        public int slot, turn, page;
        public bool rewardGranted, leaving;
        public string[] reaction;
        public VisitorEmotion emotion;
        public List<string> warnings = new();
        public List<string> seen = new();
        public List<int> turns = new();
    }

    public class DayCycleController : MonoBehaviour
    {
        [Inject] private SaveManager saves;
        [Inject] private SceneTransitionService transitions;
        private AudienceProgress pending;
        private DialogueNode node;
        private int page, offset;
        private bool rewardGranted;
        private string[] reaction;
        private VisitorEmotion reactionEmotion;

        public AudienceProgress Capture()
        {
            if (pending != null) return pending;
            if (state == DayState.Idle || state == DayState.EndOfDay || visitor.currentCard == null) return null;
            var snapshot = new AudienceProgress
            {
                slot = currentSlotIndex, card = visitor.currentCard.name,
                turn = deckManager.currentTurn, leaving = state == DayState.VisitorLeaving
            };
            if (state != DayState.VisitorComing)
            {
                snapshot.node = node?.id;
                snapshot.page = page;
                snapshot.rewardGranted = rewardGranted;
                snapshot.reaction = reaction;
                snapshot.emotion = reactionEmotion;
            }
            foreach (var warning in warningManager.Pending) snapshot.warnings.Add(warning.name);
            foreach (var entry in deckManager.last_seen)
            {
                snapshot.seen.Add(entry.Key.name);
                snapshot.turns.Add(entry.Value);
            }
            return snapshot;
        }

        private CardData FindCard(string cardName)
        {
            var card = deckManager.AllCards.Find(c => c != null && c.name == cardName);
            if (card != null) return card;
            foreach (var entry in warningManager.config.warnings)
                if (entry.warningCard != null && entry.warningCard.name == cardName) return entry.warningCard;
            return null;
        }

        private void RestoreAudience()
        {
            currentSlotIndex = pending.slot;
            deckManager.currentTurn = pending.turn;
            for (int i = 0; i < pending.seen.Count; i++)
            {
                var seen = FindCard(pending.seen[i]);
                if (seen != null) deckManager.last_seen[seen] = pending.turns[i];
            }
            warningManager.Restore(pending.warnings.ConvertAll(FindCard).FindAll(c => c != null));
            var card = FindCard(pending.card);
            if (pending.leaving || card == null)
            {
                if (card == null) Debug.LogWarning($"Не найдена карточка {pending.card}");
                pending = null;
                NextVisitor();
                return;
            }
            state = DayState.VisitorComing;
            visitor.Spawn(card);
        }

        public CardManager cardManager;
        public DeckManager deckManager;
        public VisitorController visitor;
        public DialogueController dialogue;
        public ChoiceUI choiceUI;
        public InventoryUI inventoryUI;

        //test
        public DayPlan dayPlan;
        public LevelLoader LevelLoader;
        public WarningManager warningManager;
        public UnityEvent onDayEnded;
        //test

        /// <summary>
        /// Событие «день окончен, игрок свободен у трона». Если оно восстановлено из сохранения, день не начинается:
        /// сцену в это состояние переводит onStateRestored самого события.
        /// </summary>
        [SerializeField] private WorldEventSaver _dayEndedEvent;

        /// <summary>Вызывается в Start, когда день действительно начинается (не восстановлен как оконченный).</summary>
        [SerializeField] private UnityEvent _onDayStarted;

        /// <summary>
        /// Вступительная катсцена дня. Её запускает _onDayStarted; день начинается, когда таймлайн остановится.
        /// Таймлайн должен сам закончиться в затемнение. Пусто — день начинается сразу.
        /// </summary>
        [SerializeField] private PlayableDirector _introCutscene;

        /// <summary>Сколько секунд экран проявляется из затемнения после вступительной катсцены.</summary>
        [SerializeField] private float _introFadeInDuration = 1f;

        enum DayState
        {
            Idle,
            VisitorComing,
            ShowingCard,
            ShowingDialogue,
            WaitingForChoice,
            VisitorLeaving,
            EndOfDay
        }

        DayState state = DayState.Idle;

        //TEST TEST TEST TEST
#if QMD_DEBUG_KEYS
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                EndDay();
            }
        }
        //TEST TEST TEST TEST
#endif

        //public int MaxVisitors = 9;
        //private int CurrentVisitor = 0;

        //private DayState CurrentState = DayState.Idle;

        //test
        public int currentSlotIndex = 0;
        //test

        [Inject] private UI.UIManager _uiManager;

        // Stopping the intro while unloading a scene must not start a new audience.
        private bool CanStartDay => isActiveAndEnabled && !transitions.IsTransitioning
            && (_dayEndedEvent == null || !_dayEndedEvent.IsTriggered);

        void StartDay()
        {
            if (!CanStartDay) return;
            if (CutsceneSkipper.IsSkipping)
            {
                StartCoroutine(StartDayAfterSkip());
                return;
            }

            _uiManager.SetDayAudience(true);
            _uiManager.EndCutscene();
            if (pending != null)
            {
                RestoreAudience();
                return;
            }
            currentSlotIndex = 0;
            NextVisitor();
        }

        private System.Collections.IEnumerator StartDayAfterSkip()
        {
            // The intro's stopped event can fire before the skipper restores FMOD audio.
            yield return new WaitUntil(() => !CutsceneSkipper.IsSkipping);
            StartDay();
        }

        void NextVisitor()
        {
            if (warningManager.HasPendingWarnings())
            {

                CardData warningCard = warningManager.GetNextWarning();


                state = DayState.VisitorComing;
                visitor.Spawn(warningCard);
                return;
            }
            //TEST

            if (currentSlotIndex >= dayPlan.slots.Count)
            {
                EndDay();
                return;
            }
            state = DayState.VisitorComing;

            DaySlot slot = dayPlan.slots[currentSlotIndex];
            CardData card = null;

            switch (slot.type)
            {
                case DaySlotType.Mandatory:
                    card = deckManager.GetMandatoryCard();
                    break;

                case DaySlotType.Random:
                    card = deckManager.GetRandomCard();
                    break;
            }

            currentSlotIndex++;

            if (card == null)
            {
                Debug.LogError("NO CARD FOR SLOT: " + slot.type);
                EndDay();
                return;
            }

            visitor.Spawn(card);

        }

        void OnVisitorArrived()
        {
            if (state != DayState.VisitorComing) return;
            var card = visitor.currentCard;
            var saved = pending;
            pending = null;
            node = string.IsNullOrEmpty(saved?.node) ? card.nodes[0] : card.FindNode(saved.node);
            if (node == null)
            {
                Debug.LogError($"В {card.name} отсутствует сохранённая ветка {saved.node}", card);
                state = DayState.VisitorLeaving;
                visitor.Despawn();
                return;
            }
            reaction = saved?.reaction;
            rewardGranted = saved?.rewardGranted ?? false;
            if (reaction != null && reaction.Length > 0)
            {
                state = DayState.WaitingForChoice;
                reactionEmotion = saved.emotion;
                offset = Mathf.Clamp(saved.page, 0, reaction.Length - 1);
                dialogue.ConfigureVisitor(card.Card_name, card.visitor != null ? card.visitor.VisitortypeSound : default);
                cardManager.SetCurrData(card);
                cardManager.ResumeReaction(reaction[offset..], reactionEmotion);
                return;
            }
            reaction = null;
            ShowNode(saved?.page ?? 0);
        }

        void ShowNode(int start)
        {
            state = DayState.ShowingDialogue;
            var card = visitor.currentCard;
            if (node.lines.Count == 0)
            {
                OnDialogueFinished();
                return;
            }
            offset = Mathf.Clamp(start, 0, node.lines.Count - 1);
            var pages = node.lines.ConvertAll(line => line.text).ToArray();
            dialogue.Show(pages[offset..], card.Card_name, card.visitor != null ? card.visitor.VisitortypeSound : default);
        }

        void OnPageStarted(int index)
        {
            page = offset + index;
            if (index > 0) rewardGranted = false;
            if (reaction == null) visitor.React(node.lines[page].emotion);
            saves.SaveGame();
        }

        void HandlePageFinished(int index)
        {
            if (state != DayState.ShowingDialogue || rewardGranted || node.lines.Count == 0) return;
            rewardGranted = true;
            var line = node.lines[page];
            if (line.reward == null || line.reward.IsEmpty) return;
            cardManager.GrantPageReward(visitor.currentCard, line);
            saves.SaveGame();
        }

        void OnVisitorLeft()
        {
            if (state == DayState.VisitorLeaving) NextVisitor();
        }

        void OnCardResolved()
        {
            if (state != DayState.WaitingForChoice) return;
            deckManager.NotifyCardShown(visitor.currentCard);
            dialogue.Hide();
            state = DayState.VisitorLeaving;
            saves.SaveGame();
            visitor.Despawn();
        }

        void OnDialogueFinished()
        {
            if (state != DayState.ShowingDialogue) return;
            HandlePageFinished(page);
            dialogue.SetNavigationInteractable(false);
            state = DayState.WaitingForChoice;
            // Предметы и Глаз, как прежде, доступны у финальной пары.
            if (!node.HasContinuation) cardManager.ShowCard(visitor.currentCard);
            bool left = cardManager.CanChoose(node.left) == ChoiceAvailability.Available;
            bool right = cardManager.CanChoose(node.right) == ChoiceAvailability.Available;
            if (!left && !right)
            {
                SkipCurrentCard();
                return;
            }

            choiceUI.SetChoiceAvailability(left, right);
            choiceUI.NoChoicesAvailable += SkipCurrentCard;
            choiceUI.Show(node.left, node.right);
            choiceUI.OnChoiceSelected += OnChoiceSelected;
        }

        void OnChoiceSelected(Choice choice)
        {
            if (state != DayState.WaitingForChoice || cardManager.CanChoose(choice) != ChoiceAvailability.Available) return;
            var card = visitor.currentCard;
            if (string.IsNullOrEmpty(choice.next))
            {
                FinishChoice();
                cardManager.ShowCard(card);
                cardManager.ResolveChoice(choice);
                return;
            }

            var next = card.FindNode(choice.next);
            if (next == null)
            {
                Debug.LogError($"В {card.name} отсутствует ветка {choice.next}", card);
                return;
            }
            FinishChoice();
            cardManager.ResolveIntermediateChoice(choice, card);
            node = next;
            rewardGranted = false;
            ShowNode(0);
        }

        void OpenReaction(string[] lines, VisitorEmotion emotion)
        {
            reaction = lines;
            reactionEmotion = emotion;
            offset = 0;
        }

        void EndDay()
        {
            //TEST
            //cardManager.SkipCard();
            dialogue.Hide();
            state = DayState.EndOfDay;
            //visitor.Despawn();
            FinishChoice();
            currentSlotIndex = dayPlan.slots.Count;
            //TEST
            _uiManager.BeginCutscene();
            _uiManager.SetDayAudience(false);
            onDayEnded.Invoke();
        }

        void Start()
        {
            // Выходим до настройки курсора: в восстановленном состоянии игрок ходит, и курсор должен остаться захваченным.
            if (_dayEndedEvent != null && _dayEndedEvent.IsTriggered)
                return;

            pending = saves.TakeAudience();
            saves.Audience = this;
            dialogue.ForwardOnly = true;
            if (string.IsNullOrEmpty(pending?.card))
            {
                pending = null;
                _onDayStarted.Invoke();
            }
            else FadeController.Instance?.FadeToClear(_introFadeInDuration);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            HUDController.instance.DisableInteractionText();
            
            visitor.OnVisitorArrived += OnVisitorArrived;
            visitor.OnVisitorLeft += OnVisitorLeft;
            cardManager.OnCardResolved += OnCardResolved;
            cardManager.ReactionStarted += visitor.React;

            cardManager.ReactionOpening += OpenReaction;
            dialogue.PageStarted += OnPageStarted;
            dialogue.OnTextFinished += OnDialogueFinished;
            dialogue.OnPageFinished += HandlePageFinished;

            //test
            choiceUI.OnEyeSelected += OnEyeSelected;

            //
            //inventoryUI.Init(this);

            //test
            cardManager.OnAnyChoiceResolved += FinishChoice;

            if (_introCutscene != null && _introCutscene.state == PlayState.Playing)
                _introCutscene.stopped += OnIntroFinished;
            else
                StartDay();
        }

        private void OnDisable()
        {
            if (_introCutscene != null) _introCutscene.stopped -= OnIntroFinished;
        }

        private void OnDestroy()
        {
            if (saves != null && saves.Audience == this) saves.Audience = null;
            if (cardManager != null) cardManager.ReactionOpening -= OpenReaction;
            if (dialogue != null) dialogue.PageStarted -= OnPageStarted;
            if (cardManager != null && visitor != null)
                cardManager.ReactionStarted -= visitor.React;
        }

        private void OnIntroFinished(PlayableDirector director)
        {
            director.stopped -= OnIntroFinished;
            if (!CanStartDay) return;
            FadeController.Instance.FadeToClear(_introFadeInDuration);
            StartDay();
        }

        //test
        public bool IsWaitingForChoice()
        {
            return state == DayState.WaitingForChoice;
        }


        //test
        void FinishChoice()
        {
            choiceUI.NoChoicesAvailable -= SkipCurrentCard;
            choiceUI.OnChoiceSelected -= OnChoiceSelected;
            choiceUI.Hide();
        }

        void OnEyeSelected()
        {
            if (state != DayState.WaitingForChoice || node.HasContinuation) return;
            SkipCurrentCard();
        }

        void SkipCurrentCard()
        {
            if (state != DayState.WaitingForChoice || reaction != null) return;
            FinishChoice();
            // У промежуточной развилки текущая карта ещё не передана CardManager.
            if (node.HasContinuation) cardManager.ShowCard(visitor.currentCard);
            cardManager.SkipCard();
        }
    }
}

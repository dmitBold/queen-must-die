using FMODUnity;
using System;
using UnityEngine;

namespace Dialogue
{
    public class DialogueController : MonoBehaviour
    {
        public event Action<int> PageStarted;
        public bool ForwardOnly { get; set; }

        public void ConfigureVisitor(string visitorName, EventReference sound)
        {
            view.set_type_sound(sound.IsNull ? DefaultTypeSound : sound);
            view.set_name(visitorName);
        }

        public event Action OnTextFinished;
        public event Action<int> OnPageFinished;

        [SerializeField] DialogueView view;

        [SerializeField] EventReference DefaultTypeSound;

        private bool isNavigationLocked = false;

        enum Mode { Normal, Reaction }
        Mode mode;

        Action onReactionClosed;
        public CanvasGroup cg;
        //TEST!!!
        public void Show(string[] pages, string card_name, EventReference typeSound)
        {
            isNavigationLocked = false;
            mode = Mode.Normal;
            view.Show();
            if (!typeSound.IsNull)
            {
                view.set_type_sound(typeSound);
            }
            else
            {
                view.set_type_sound(DefaultTypeSound);
            }
            view.set_name(card_name);
            view.SetSkipVisible(true);
            view.PlayText(pages);
            view.SetBackVisible(!ForwardOnly && view.typewriter.CanGoBack);
        }

        public void ShowReaction(string[] text, Action onClosed)
        {
            isNavigationLocked = false;
            mode = Mode.Reaction;
            onReactionClosed = onClosed;
            view.Show();

            view.PlayText(text);

            view.SetSkipVisible(true);
            view.SetBackVisible(false);
        }

        public void OnSkipPressed()
        {
            if (isNavigationLocked) return;
            var result = view.Skip();

            if (!isNavigationLocked)
            {
                view.SetBackVisible(!ForwardOnly && view.typewriter.CanGoBack);
            }
            if (mode == Mode.Normal) return;

            if (mode == Mode.Reaction && result == TypewriterEffect.SkipResult.DialogueFinished)
            {
                view.Hide();
                onReactionClosed?.Invoke();
            }
        }

        public void OnBackPressed()
        {
            if (ForwardOnly || isNavigationLocked) return;
            view.typewriter.back();
            view.SetBackVisible(!ForwardOnly && view.typewriter.CanGoBack);
        }

        public void Hide()
        {
            view.Hide();
        }

        public void Start()
        {
            view.Hide();
            view.typewriter.OnPageStarted += index => PageStarted?.Invoke(index);
            view.typewriter.OnDialogueFinished += HandleTypewriterFinished;
            view.typewriter.OnDialogueBack += HandleTypewriterBack;
            view.typewriter.OnPageFinished += HandlePageFinished;
        }

        void HandlePageFinished(int page)
        {
            if (mode == Mode.Normal)
                OnPageFinished?.Invoke(page);
        }

        public void SetNavigationInteractable(bool interactable)
        {
            isNavigationLocked = !interactable;
            if (interactable)
            {
                view.SetSkipVisible(true);
                view.SetBackVisible(!ForwardOnly && view.typewriter.CanGoBack);
            }
            else
            {
                view.SetSkipVisible(false);
                view.SetBackVisible(false);
            }
        }

        void HandleTypewriterFinished()
        {
            if (mode != Mode.Normal)
                return;

            view.SetSkipVisible(false);
            OnTextFinished?.Invoke();
        }

        void HandleTypewriterBack()
        {
            view.SetSkipVisible(true);
        }

        void Update()
        {
            if (isNavigationLocked || !view.canSkip() || (cg != null && cg.alpha < 0.1f)) return;
            // The button already handles its own click on release.
            if ((Input.GetMouseButtonDown(0) && !view.PointerOverSkip()) ||
                (ForwardOnly && Input.GetKeyDown(KeyCode.Space)))
                OnSkipPressed();
        }
    }
}

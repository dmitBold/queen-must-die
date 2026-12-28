using Core;
using EasyTextEffects.Editor.MyBoxCopy.Extensions;
using FMODUnity;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;
using Zenject;

namespace NightCycle
{
    public class NightDialogueManager : MonoBehaviour
    {
        public static NightDialogueManager Instance;
        public event  Action DialogEnded;
        
        [Header("UI ������")]
        [SerializeField] private TextMeshProUGUI dialogueName;
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private NightTypewriter typewriter;

        private string[] currentPages;
        private List<DialogueEntry> currentEntries;
        private EventReference generalTypeSound;
        private string defaultName = " ";
        private int currentPageIndex;
        private NightDialogueInteractable currentNPC;
        private PlayerInteraction playerInteraction;

        private PlayableDirector currentDirector;
        // Director whose timeline dialogue is currently shown (paused or not).
        private PlayableDirector currentTimelineDirector;

        //test
        public CinemachineBrain cameraBrain;
        private AudioService _audioService;

        //Test
        private Action currentDialogueCallback;
        //public CanvasGroup cg;
        //Test

        [Inject]
        public void Constructor(AudioService audioService)
        {
            _audioService = audioService;
        }
        //test

        [Inject]
        private void Construct([InjectOptional] PlayerInteraction playerInteraction)
        {
            this.playerInteraction = playerInteraction;
        }

        void Awake()
        {
            dialoguePanel.SetActive(false);
            Instance = this;
        }

        void Update()
        {
            if (dialoguePanel.activeSelf && Input.GetMouseButtonDown(0))
            {
                /*if (cg != null && cg.alpha < 0.1f)
                {
                    Debug.Log("BBBB");
                    return;
                }
                else
                {
                    Debug.Log("AAAA");
                    Debug.Log(cg.alpha);
                }
                Debug.Log("CCCC");*/
                HandleClick();
            }
        }

        public void StartDialogue(NightDialogueInteractable npc, string[] pages, Action onComplete = null)
        {
            if (pages == null || pages.Length == 0) return;

            currentNPC = npc;
            currentPages = pages;
            //currentNames = null;
            currentEntries = null;

            currentPageIndex = 0;

            currentDirector = null;
            currentTimelineDirector = null;

            currentDialogueCallback = onComplete;

            dialoguePanel.SetActive(true);
            PlayCurrentPage();
        }

        public void StartDialogue(NightDialogueInteractable npc, string[] pages, List<DialogueEntry> entrys, EventReference typesound, Action onComplete = null)
        {
            typewriter.SetTypeSound(typesound);
            generalTypeSound = typesound;
            if (pages == null || pages.Length == 0) return;

            currentEntries = entrys;

            currentNPC = npc;
            currentPages = pages;
            currentPageIndex = 0;

            currentDirector = null;
            currentTimelineDirector = null;

            currentDialogueCallback = onComplete;

            dialoguePanel.SetActive(true);

            PlayCurrentPage();
        }

        public void StartDialogue(NightDialogueInteractable npc, string[] pages, string[] dialNames, Action onComplete = null)
        {
            if (pages == null || pages.Length == 0) return;
            /*if (dialNames[currentPageIndex] != null && dialNames.Length > 0) { 
                dialogueName.text = dialNames[currentPageIndex];
                dialogueName.ForceMeshUpdate();
            }*/

            currentNPC = npc;
            currentPages = pages;
            currentEntries = BuildEntries(pages.Length, dialNames);
            currentPageIndex = 0;

            currentDirector = null;
            currentTimelineDirector = null;

            currentDialogueCallback = onComplete;

            dialoguePanel.SetActive(true);

            PlayCurrentPage();
        }

        private void HandleClick()
        {
            if (typewriter.IsTyping)
            {
                typewriter.SkipTyping();
            }
            else
            {
                currentPageIndex++;

                if (currentPageIndex < currentPages.Length)
                {
                    PlayCurrentPage();
                }
                else
                {
                    EndDialogue();
                    //playerInteraction.ForceExitFocus();
                    //
                    if (currentNPC != null)
                    {
                        currentNPC.dialogue_sounds_index = 0;
                    }
                    //
                }
            }
        }

        private void PlayCurrentPage()
        {
            string resolvedName = defaultName;

            if (currentEntries != null && currentPageIndex < currentEntries.Count && !string.IsNullOrEmpty(currentEntries[currentPageIndex].dialogueName))
            {
                resolvedName = currentEntries[currentPageIndex].dialogueName;
            }
            if (currentEntries != null && currentPageIndex < currentEntries.Count && !currentEntries[currentPageIndex].dialogueSsound.IsNull)
            {
                Debug.Log("TEST!");
                typewriter.SetTypeSound(currentEntries[currentPageIndex].dialogueSsound);
            }
            else
            {
                typewriter.SetTypeSound(generalTypeSound);
            }

            // Выводим имя в UI
            if (dialogueName != null)
            {
                dialogueName.text = resolvedName;
                dialogueName.ForceMeshUpdate();
            }
            //TEST



            /*if (currentNPC != null)
            {
                //
                if (currentNPC.dialogue_sounds_index < currentEntries.Count)
                {
                    _audioService.PlayFMODEvent(currentNPC.dialogue_sounds[currentNPC.dialogue_sounds_index]);
                }
                currentNPC.dialogue_sounds_index += 1;
            }*/
            //

            // В катсцене реплики говорят разные персонажи, поэтому звук меняется на каждой странице.
            // Без этого печать шла со звуком последнего NPC, с которым говорила Бет.
            if (currentTimelineDirector != null)
            {
                typewriter.SetTypeSound(GetTimelineTypeSound(currentPageIndex));
            }

            typewriter.TypeText(currentPages[currentPageIndex]);
        }

        private EventReference GetTimelineTypeSound(int pageIndex)
        {
            if (currentEntries == null || pageIndex >= currentEntries.Count) return default;
            return currentEntries[pageIndex].dialogueSsound;
        }

        /*public void EndDialogue()
    {
        dialoguePanel.SetActive(false);
    }*/

        /*public void EndDialogue()
    {
        dialoguePanel.SetActive(false);

        if (currentDirector != null)
        {
            //currentDirector.Play();
            currentDirector.playableGraph.GetRootPlayable(0).SetSpeed(1);
            //TEST TEST
            if (cameraBrain != null)
            {
                cameraBrain.enabled = true;
            }
            //TEST TEST
            currentDirector = null;
        }

    }*/

        public void EndDialogue()
        {
            dialoguePanel.SetActive(false);
            currentTimelineDirector = null;
            //dialogueName.ClearMesh();
            dialogueName.text = "";
            if (currentDirector != null)
            {
                //playerInteraction.ForceExitFocus();
                if (cameraBrain != null)
                {
                    cameraBrain.enabled = true;
                }

                currentDirector.playableGraph.GetRootPlayable(0).SetSpeed(1);
                currentDirector = null;
            }
            else
            {
                if (playerInteraction != null)
                {
                    playerInteraction.ForceExitFocus();
                }

                currentNPC = null;
            }

            DialogEnded?.Invoke();

            currentDialogueCallback?.Invoke();
            currentDialogueCallback = null;
        }

        /// <summary>
        /// Completes the dialogue shown by the given timeline as if the player clicked through it.
        /// Used when the cutscene is skipped.
        /// </summary>
        public void CompleteTimelineDialogue(PlayableDirector director)
        {
            if (director == null || currentTimelineDirector != director || !dialoguePanel.activeSelf) return;

            typewriter.StopTyping();
            EndDialogue();
        }

        /// <summary>
        /// Открыто ли сейчас окно реплики из таймлайна этого режиссёра. По нему персонаж катсцены понимает, что сейчас говорит с Бет.
        /// </summary>
        public bool IsShowingTimelineDialogue(PlayableDirector director)
        {
            return director != null && currentTimelineDirector == director && dialoguePanel.activeSelf;
        }

        public void ForceEndDialogue()
        {
            dialoguePanel.SetActive(false);

            typewriter.StopTyping();
        }


        private static List<DialogueEntry> BuildEntries(int count, string[] names, EventReference[] sounds = null)
        {
            var entries = new List<DialogueEntry>(count);
            for (int i = 0; i < count; i++)
            {
                entries.Add(new DialogueEntry
                {
                    dialogueName = names != null && i < names.Length ? names[i] : null,
                    dialogueSsound = sounds != null && i < sounds.Length ? sounds[i] : default
                });
            }
            return entries;
        }

        public void StartTimelineDialogue(string[] pages, PlayableDirector director, bool pauseTimeline)
        {
            if (pages == null || pages.Length == 0) return;

            if (CutsceneSkipper.IsSkipping)
            {
                // Skipped cutscene: the dialogue counts as read without being shown.
                DialogEnded?.Invoke();
                return;
            }

            currentTimelineDirector = director;

            currentNPC = null;
            currentPages = pages;
            currentEntries = null;
            currentPageIndex = 0;

            if (pauseTimeline && director != null)
            {
                currentDirector = director;
                //currentDirector.Pause();
                currentDirector.playableGraph.GetRootPlayable(0).SetSpeed(0);
                //TEST TEST
                if (cameraBrain != null)
                {
                    cameraBrain.enabled = false;
                }
                //TEST TEST
            }

            dialoguePanel.SetActive(true);
            PlayCurrentPage();
        }

        /// <summary>
        /// Показывает реплики клипа таймлайна. typeSounds задают звук набора каждой реплики по индексу; пустой элемент — звук по умолчанию.
        /// </summary>
        public void StartTimelineDialogue(string[] pages, string[] dialNames, EventReference[] typeSounds, PlayableDirector director, bool pauseTimeline)
        {
            if (pages == null || pages.Length == 0) return;

            if (CutsceneSkipper.IsSkipping)
            {
                // Skipped cutscene: the dialogue counts as read without being shown.
                DialogEnded?.Invoke();
                return;
            }

            currentTimelineDirector = director;

            currentNPC = null;
            currentPages = pages;
            currentEntries = BuildEntries(pages.Length, dialNames, typeSounds);
            currentPageIndex = 0;

            if (pauseTimeline && director != null)
            {
                currentDirector = director;
                //currentDirector.Pause();
                currentDirector.playableGraph.GetRootPlayable(0).SetSpeed(0);
                //TEST TEST
                if (cameraBrain != null)
                {
                    cameraBrain.enabled = false;
                }
                //TEST TEST
            }

            dialoguePanel.SetActive(true);
            PlayCurrentPage();
        }
    }
}
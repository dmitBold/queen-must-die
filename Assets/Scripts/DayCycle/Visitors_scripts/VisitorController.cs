using System;
using Cards;
using Environment;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Zenject;
using Core;
using FMODUnity;

namespace Visitors
{
    public class VisitorController : MonoBehaviour
    {
        public event Action OnVisitorArrived;
        public event Action OnVisitorLeft;

        [SerializeField] private CageController cage;
        [SerializeField] private Transform visitorSlot;

        private GameObject currentVisitor;
        private Animator model;
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClip currentClip;
        private int channel;
        private float elapsed;
        private float blendTime;
        public CardData currentCard;

        public EventReference cage_arrive;
        public EventReference cage_leave;

        private AudioService _audioService;

        [Inject]
        public void Constructor(AudioService audioService)
        {
            _audioService = audioService;
        }

        void Awake()
        {
            cage.OnArrived += Arrived;
            cage.OnLeft += Left;
        }

        public void Spawn(CardData card)
        {
            currentCard = card;
            if (currentCard.visitor != null && currentCard.visitor.prefab != null)
            {
                var visitorPrefab = currentCard.visitor.prefab;
                currentVisitor = Instantiate(visitorPrefab, visitorSlot);

                currentVisitor.transform.localRotation = Quaternion.Euler(card.visitor.localRotation);
                currentVisitor.transform.localScale = Vector3.one * card.visitor.scaleMultiplier;
                currentVisitor.transform.localPosition = card.visitor.localOffset;
                model = currentVisitor.GetComponentInChildren<Animator>();
                PlayIdle();
            }

            _audioService.PlayFMODEvent(cage_arrive);

            cage.PlayArrival();
        }

        public void React(VisitorEmotion emotion)
        {
            if (currentVisitor != null && currentVisitor.TryGetComponent<IVisitorReaction>(out var reaction))
            {
                reaction.React(emotion);
                return;
            }
            if (model == null || currentCard == null) return;
            var clip = Pick(currentCard.visitor.Reactions(emotion));
            if (clip != null) Play(clip, currentCard.visitor.reactionBlend);
            else PlayIdle();
        }

        // Cosmetic variation must not advance the random stream used by the deck.
        private readonly System.Random animationRandom = new System.Random();

        private AnimationClip Pick(AnimationClip[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            int start = animationRandom.Next(pool.Length);
            for (int i = 0; i < pool.Length; i++)
            {
                var clip = pool[(start + i) % pool.Length];
                if (clip != null && !clip.legacy && clip.length > 0) return clip;
            }
            return null;
        }

        private void PlayIdle()
        {
            if (model == null) return;
            var idle = Pick(currentCard.visitor.idle);
            if (idle != null) Play(idle, currentCard.visitor.idleBlend);
            else StopPlayback();
        }

        private void Play(AnimationClip clip, float transition)
        {
            blendTime = Mathf.Max(0.01f, transition);
            if (!graph.IsValid())
            {
                graph = PlayableGraph.Create("Visitor animations");
                mixer = AnimationMixerPlayable.Create(graph, 2);
                AnimationPlayableOutput.Create(graph, "Visitor", model).SetSourcePlayable(mixer);
                graph.Play();
            }

            channel = 1 - channel;
            var previous = mixer.GetInput(channel);
            if (previous.IsValid())
            {
                mixer.DisconnectInput(channel);
                graph.DestroyPlayable(previous);
            }
            var input = AnimationClipPlayable.Create(graph, clip);
            input.SetSpeed(Mathf.Max(0.01f, currentCard.visitor.animationSpeed));
            bool first = currentClip == null;
            mixer.ConnectInput(channel, input, 0, first ? 1f : 0f);
            mixer.SetInputWeight(1 - channel, first ? 0f : 1f);
            currentClip = clip;
            elapsed = 0;
        }

        private void Update()
        {
            if (!graph.IsValid()) return;
            elapsed += Time.deltaTime;
            if (mixer.GetInput(1 - channel).IsValid())
            {
                float weight = Mathf.Clamp01(elapsed / blendTime);
                mixer.SetInputWeight(channel, weight);
                mixer.SetInputWeight(1 - channel, 1 - weight);
            }
            if (mixer.GetInput(channel).GetTime() < currentClip.length) return;
            var idle = currentCard.visitor.idle;
            // A single looping idle can keep its time without mixing into a copy of itself.
            if (currentClip.isLooping && idle is { Length: 1 } && idle[0] == currentClip) return;
            PlayIdle();
        }

        private void StopPlayback()
        {
            if (graph.IsValid()) graph.Destroy();
            currentClip = null;
        }

        private void OnDestroy()
        {
            StopPlayback();
        }

        public void Despawn()
        {
            _audioService.PlayFMODEvent(cage_leave);
            cage.PlayLeave();
        }

        void Arrived()
        {
            if (currentCard == null)
            {
                Debug.LogError("Arrived but currentCard is null");
                return;
            }
            if (currentCard.visitor == null || currentCard.visitor.prefab == null)
            {
                Debug.LogWarning("Card has no visitor data, spawning empty cage");
                OnVisitorArrived?.Invoke();
                return;
            }


            _audioService.PlayFMODEvent(currentCard.visitor.arrivalSound);

            //var visitorPrefab = currentCard.visitor.prefab;
            //currentVisitor = Instantiate(visitorPrefab, visitorSlot);
            //currentVisitor.transform.localPosition = Vector3.zero;

            if (currentCard.visitor != null)
            {
                var anim = currentVisitor.GetComponent<Animator>();
                if (anim != null && !graph.IsValid())
                {
                    anim.runtimeAnimatorController = currentCard.visitor.animator;
                }
            }

            OnVisitorArrived?.Invoke();
        }

        void Left()
        {
            StopPlayback();
            model = null;
            if (currentVisitor != null)
            {
                Destroy(currentVisitor);
            }

            currentVisitor = null;
            currentCard = null;

            OnVisitorLeft?.Invoke();
        }

        /*public void OnCageArrived()
    {
        Arrived();
    }

    public void OnCageLeft()
    {
        Left();
    }*/

    }
}

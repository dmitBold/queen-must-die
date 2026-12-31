using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Visitors
{
    [RequireComponent(typeof(Animator))]
    public sealed class JulietVisitor : MonoBehaviour, IVisitorReaction
    {
        // Ordered by VisitorEmotion. The base layer keeps the feet planted in the cage.
        [SerializeField] AnimationClip[] clips;
        static readonly float[] Speed = { .93f, 1.08f, 1.1f, .99f, .93f };
        static readonly float[] Strength = { 1f, .68f, .61f, .9f, .94f };
        const float BlendScale = 1.5f;
        PlayableGraph graph;
        AnimationLayerMixerPlayable mixer;
        AnimationClipPlayable[] poses;
        int selected;
        float elapsed, idleTime;

        void Start()
        {
            var actor = GetComponent<Animator>();
            graph = PlayableGraph.Create("Juliet");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationLayerMixerPlayable.Create(graph, clips.Length);
            AnimationPlayableOutput.Create(graph, "Juliet", actor).SetSourcePlayable(mixer);
            var mask = new AvatarMask();
            foreach (var part in new[] { AvatarMaskBodyPart.Root, AvatarMaskBodyPart.LeftLeg,
                AvatarMaskBodyPart.RightLeg, AvatarMaskBodyPart.LeftFootIK, AvatarMaskBodyPart.RightFootIK })
                mask.SetHumanoidBodyPartActive(part, false);

            poses = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                poses[i] = AnimationClipPlayable.Create(graph, clips[i]);
                poses[i].SetSpeed(0);
                if (i > 0) mixer.SetLayerMaskFromAvatarMask((uint)i, mask);
                mixer.ConnectInput(i, poses[i], 0, i == 0 ? 1 : 0);
            }
            Destroy(mask);
            graph.Play();
            graph.Evaluate(0);
        }

        public void React(VisitorEmotion emotion)
        {
            selected = (int)emotion;
            elapsed = 0;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            idleTime = (idleTime + dt * Speed[0]) % clips[0].length;
            poses[0].SetTime(idleTime);
            float weight = 0;
            if (selected != 0)
            {
                elapsed += dt * Speed[selected];
                float remaining = clips[selected].length - elapsed;
                if (remaining <= 0) selected = 0;
                else
                {
                    poses[selected].SetTime(elapsed);
                    float fade = Mathf.Min(elapsed / (.35f * BlendScale), remaining / (.45f * BlendScale));
                    weight = Strength[selected] * Mathf.SmoothStep(0, 1, fade);
                }
            }
            for (int i = 1; i < poses.Length; i++)
                mixer.SetInputWeight(i, Mathf.MoveTowards(mixer.GetInputWeight(i),
                    i == selected ? weight : 0, dt * 4 / BlendScale));
            graph.Evaluate(0);
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}

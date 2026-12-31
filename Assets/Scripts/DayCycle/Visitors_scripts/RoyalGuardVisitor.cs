using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Visitors
{
    // The audience uses the visible knight directly, independent of the old visitor rig.
    public sealed class RoyalGuardVisitor : MonoBehaviour, IVisitorReaction
    {
        [SerializeField] AnimationClip idle, restless, aggression, sadness, attention;
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] tracks;
        Animator actor;
        VisitorEmotion emotion;
        float elapsed;
        double idleTime;

        public void Bind(Animator target)
        {
            actor = target;
            actor.enabled = true;
            actor.applyRootMotion = false;
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            actor.Rebind();
            graph = PlayableGraph.Create("Royal Guardsman");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var clips = new[] { idle, restless, aggression, sadness, attention };
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            tracks = new AnimationClipPlayable[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                tracks[i] = AnimationClipPlayable.Create(graph, clips[i]);
                tracks[i].SetSpeed(0);
                graph.Connect(tracks[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Pose", actor).SetSourcePlayable(mixer);
            graph.Play();
        }

        public void React(VisitorEmotion value)
        {
            emotion = value;
            elapsed = 0;
        }

        float Pulse(float start, float peak, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.Min((elapsed-start)/(peak-start), (end-elapsed)/(end-peak)));

        public void EvaluatePose(float dt)
        {
            elapsed += dt;
            idleTime += dt * .82;
            tracks[0].SetTime(idleTime % idle.length);
            for (int i = 1; i < tracks.Length; i++) mixer.SetInputWeight(i, 0);
            float weight = 0;
            if (emotion != VisitorEmotion.None)
            {
                var track = tracks[(int)emotion];
                float speed = emotion switch
                {
                    VisitorEmotion.Aggression => .94f,
                    VisitorEmotion.Sadness => .72f,
                    _ => 1f
                };
                bool joy = emotion == VisitorEmotion.Joy;
                float length = track.GetAnimationClip().length;
                float duration = joy ? 1.9f : length / speed;
                if (elapsed >= duration) emotion = VisitorEmotion.None;
                else
                {
                    track.SetTime(joy ? idleTime % length : elapsed * speed);
                    weight = Mathf.SmoothStep(0, 1, Mathf.Min(elapsed, duration-elapsed) / .26f);
                    mixer.SetInputWeight((int)emotion, weight);
                }
            }
            mixer.SetInputWeight(0, 1-weight);
            graph.Evaluate(0);
            if (emotion != VisitorEmotion.Joy) return;

            // Two unequal nods over Standard Idle, as in showcase A.
            var axis = actor.transform.right;
            actor.GetBoneTransform(HumanBodyBones.Chest).Rotate(axis, -4*Pulse(0,.43f,1.9f), Space.World);
            float nod = -6*Pulse(0,.32f,.76f)+15*Pulse(.4f,.72f,1.12f)+8*Pulse(1,1.28f,1.77f);
            actor.GetBoneTransform(HumanBodyBones.Head).Rotate(axis, nod, Space.World);
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}

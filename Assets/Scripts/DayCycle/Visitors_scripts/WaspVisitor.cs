using UnityEngine;

namespace Visitors
{
    public interface IVisitorReaction
    {
        void React(VisitorEmotion emotion);
    }

    public sealed class WaspVisitor : MonoBehaviour, IVisitorReaction
    {
        [SerializeField] private Transform model;
        [SerializeField] private ParticleSystem swarm;

        private Quaternion restRotation;
        private Vector3 restScale;
        private ParticleSystem.Particle[] particles;
        private Vector3 target, pose, velocity;
        private float elapsed, hold;

        private void Awake()
        {
            restRotation = model.localRotation;
            restScale = model.localScale;
            particles = new ParticleSystem.Particle[swarm.main.maxParticles];
        }

        public void React(VisitorEmotion emotion)
        {
            // Pitch and roll in degrees, vertical change as a fraction of height.
            target = emotion switch
            {
                VisitorEmotion.Restless => new Vector3(0f, 0.38f, -0.001f),
                VisitorEmotion.Aggression => new Vector3(-0.48f, 0f, -0.002f),
                VisitorEmotion.Sadness => new Vector3(-0.25f, -0.12f, -0.006f),
                VisitorEmotion.Joy => new Vector3(0.16f, 0.10f, 0.004f),
                _ => Vector3.zero
            };
            hold = 1.6f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            elapsed += dt;
            hold -= dt;
            if (hold <= 0f) target = Vector3.zero;
            pose = Vector3.SmoothDamp(pose, target, ref velocity, 0.55f);

            // The FBX pivot is at the feet. Keep the cage slot and lights stationary.
            float breath = Mathf.Sin(elapsed * 1.12f);
            model.localRotation = Quaternion.Euler(pose.x, 0f, pose.y + 0.13f * Mathf.Sin(elapsed * 0.83f)) * restRotation;
            model.localScale = restScale + Vector3.up * (restScale.y * (pose.z + 0.0018f * breath));
        }

        private void LateUpdate()
        {
            // The local unit sphere becomes an ellipsoid inside the bars via the emitter scale.
            int count = swarm.GetParticles(particles);
            bool changed = false;
            for (int i = 0; i < count; i++)
            {
                ref var particle = ref particles[i];
                if (particle.position.sqrMagnitude <= 1f) continue;
                Vector3 normal = particle.position.normalized;
                particle.position = normal * 0.98f;
                float outward = Vector3.Dot(particle.velocity, normal);
                if (outward > 0f) particle.velocity -= 2f * outward * normal;
                changed = true;
            }
            if (changed) swarm.SetParticles(particles, count);
        }
    }
}


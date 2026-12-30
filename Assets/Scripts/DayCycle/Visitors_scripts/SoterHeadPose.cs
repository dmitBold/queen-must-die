using UnityEngine;

namespace Visitors
{
    [RequireComponent(typeof(Animator))]
    public sealed class SoterHeadPose : MonoBehaviour
    {
        // Trade.prefab head rotation in model space, adjusted for the humanoid's reversed facing.
        [SerializeField] private Vector3 restingAngles = new Vector3(-15.58f, 182.31f, 11.43f);
        [SerializeField] private float extraDown = 6f;
        [SerializeField, Range(0f, 1f)] private float motion = 0.16f;
        [SerializeField, Min(0f)] private float maxMotion = 3f;

        private static readonly Quaternion Neutral = Quaternion.Euler(-3.28f, 180f, 0f);
        private Transform head;
        private Transform leftArm, rightArm, leftHand, rightHand;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        private void LateUpdate()
        {
            if (!head) return;
            var animated = Quaternion.Inverse(transform.rotation) * head.rotation;
            var delta = Quaternion.Slerp(Quaternion.identity, animated * Quaternion.Inverse(Neutral), motion);
            delta = Quaternion.RotateTowards(Quaternion.identity, delta, maxMotion);
            head.rotation = transform.rotation * delta * Quaternion.Euler(restingAngles - Vector3.right * extraDown);

            // Turn both arms about the same shoulder axis so the palms still meet below the brim.
            var axis = (rightArm.position - leftArm.position).normalized;
            if (Vector3.Dot(axis, transform.right) < 0) axis = -axis;
            float height = Mathf.Min(transform.InverseTransformPoint(leftHand.position).y,
                                     transform.InverseTransformPoint(rightHand.position).y);
            float lower = Mathf.SmoothStep(0f, 23f, Mathf.InverseLerp(1.26f, 1.69f, height));
            if (lower > 0f)
            {
                var correction = Quaternion.AngleAxis(lower, axis);
                leftArm.rotation = correction * leftArm.rotation;
                rightArm.rotation = correction * rightArm.rotation;
            }
        }
    }
}

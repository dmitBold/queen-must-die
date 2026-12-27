using UnityEngine;

public sealed class GuardIdleVariation : StateMachineBehaviour
{
    private static readonly int LookAround = Animator.StringToHash("Base Layer.Look Around");
    private static readonly int Stretch = Animator.StringToHash("Base Layer.Stretch");
    private float nextVariation;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        nextVariation = Random.Range(8f, 50f) / stateInfo.length;
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (stateInfo.normalizedTime < nextVariation || animator.IsInTransition(layerIndex))
            return;

        nextVariation = float.PositiveInfinity;
        animator.CrossFadeInFixedTime(Random.value < 0.5f ? LookAround : Stretch, 0.5f, layerIndex, 0f);
    }
}

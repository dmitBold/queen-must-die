using FMODUnity;
using UnityEngine;
using UnityEngine.Timeline;

namespace Visitors
{
    public enum VisitorEmotion
    {
        [InspectorName("Без реакции")] None = 0,
        [InspectorName("Беспокойство")] Restless = 1,
        [InspectorName("Агрессия")] Aggression = 2,
        [InspectorName("Смирение / грусть")] Sadness = 3,
        [InspectorName("Радость")] Joy = 4
    }

    [CreateAssetMenu(fileName = "VisitorData", menuName = "Scriptable Objects/VisitorData")]
    public class VisitorData : ScriptableObject
    {
        public GameObject prefab;
        public EventReference arrivalSound;
        public RuntimeAnimatorController animator;
        [Header("Анимации просителя")]
        [InspectorName("Ожидание")] public AnimationClip[] idle;
        [InspectorName("Беспокойство")] public AnimationClip[] restless;
        [InspectorName("Агрессия")] public AnimationClip[] aggression;
        [InspectorName("Смирение / грусть")] public AnimationClip[] sadness;
        [InspectorName("Радость")] public AnimationClip[] joy;
        [Min(0.01f), InspectorName("Скорость анимаций")] public float animationSpeed = 1f;
        [Min(0.01f), InspectorName("Переход к эмоции (с)")] public float reactionBlend = 0.16f;
        [Min(0.01f), InspectorName("Возврат в ожидание (с)")] public float idleBlend = 0.16f;

        public AnimationClip[] Reactions(VisitorEmotion emotion) => emotion switch
        {
            VisitorEmotion.Restless => restless,
            VisitorEmotion.Aggression => aggression,
            VisitorEmotion.Sadness => sadness,
            VisitorEmotion.Joy => joy,
            _ => null
        };

        [Header("Timeline")]
        public TimelineAsset arrivalTime;
        public TimelineAsset leavelTime;
        public EventReference VisitortypeSound;

        [Header("Placement Settings")]
        public Vector3 localOffset;    // �������� ������������ �����
        public Vector3 localRotation;  // ������� (� ��������)
        public float scaleMultiplier = 1f;
    }
}

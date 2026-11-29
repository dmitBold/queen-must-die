using FMODUnity;
using UnityEngine;
using UnityEngine.Playables;

namespace NightCycle
{
    [System.Serializable]
    public class DialogueClip : PlayableAsset
    {
        [Header("��������� �������")]
        [TextArea(3, 5)]
        public string[] dialoguePages;
        public string[] dialogueNames;

        /// <summary>
        /// Звук набора текста для каждой реплики, по индексу как dialogueNames.
        /// Пустой элемент или нехватка элементов — звук по умолчанию из NightTypewriter.
        /// </summary>
        [SerializeField] private EventReference[] _typeSounds;

        [Tooltip("���������� �� ��������, ���� ���� ������?")]
        public bool pauseTimeline = true;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<DialogueBehaviour>.Create(graph);
            var behaviour = playable.GetBehaviour();

            behaviour.dialoguePages = dialoguePages;
            behaviour.dialogueNames = dialogueNames;
            behaviour.typeSounds = _typeSounds;
            behaviour.pauseTimeline = pauseTimeline;

            return playable;
        }
    }
}
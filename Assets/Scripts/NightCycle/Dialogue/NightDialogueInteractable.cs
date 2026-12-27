using Core;
using FMODUnity;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Animations.Rigging;
using Zenject;

namespace NightCycle
{

    [System.Serializable]
    public class DialogueEntry
    {
        public string dialogueName;
        public EventReference dialogueSsound;
    }

    [RequireComponent(typeof(Interactable))]
    public class NightDialogueInteractable : MonoBehaviour, IFocusable
    {
        [Header("��������� �������")]
        [TextArea(3, 5)]
        public string[] dialoguePages;
        //TEST
        public EventReference interact_sound;
        public EventReference typeSound;
        bool play_once = true;

        public List<DialogueEntry> dialogues;

        public int dialogue_sounds_index = 0;
        //TEST

        //test
        [Header("События после диалога")]
        public UnityEvent onDialogueCompleted;
        public bool triggerEventOnlyOnce = true;
        private bool hasTriggeredEvent = false;
        //test

        [Header("Открытие и закрытие диалога")]
        /// <summary>Вызывается при каждом открытии диалога, например чтобы персонаж начал говорить.</summary>
        [SerializeField] private UnityEvent _onDialogueStarted;
        /// <summary>Вызывается при каждом закрытии диалога: и после последней реплики, и при выходе из него раньше.</summary>
        [SerializeField] private UnityEvent _onDialogueClosed;

        [Header("Взгляд на игрока")]
        /// <summary>Сколько секунд голова поворачивается к игроку в начале диалога и возвращается после него.</summary>
        [SerializeField] private float _headTurnDuration = 0.6f;
        /// <summary>Сглаживание слежения за игроком: чем больше, тем ленивее голова догоняет его движения.</summary>
        [SerializeField] private float _headFollowSmoothTime = 0.25f;

        private const float HEAD_TARGET_START_DISTANCE = 2f;

        private AudioService _audioService;
        // Optional: объекты с диалогом стоят и в сценах без игрока.
        [InjectOptional] private FirstPersonController _player;

        private Rig _headLookRig;
        private Transform _headLookTarget;
        private Transform _headBone;
        private bool _isLookingAtPlayer;
        private Vector3 _headTargetVelocity;

        [Inject]
        public void Constructor(AudioService audioService)
        {
            _audioService = audioService;
        }

        private void Awake()
        {
            // Слежение головой включается само, если на объекте есть риг с Multi-Aim Constraint;
            // цель берётся из первого источника первой такой констрейнты. Риги без неё (например, у мёртвых големов) не трогаем.
            MultiAimConstraint aim = GetComponentInChildren<MultiAimConstraint>();
            if (aim == null) return;

            _headLookRig = aim.GetComponentInParent<Rig>();
            if (_headLookRig == null || aim.data.sourceObjects.Count == 0 || aim.data.sourceObjects[0].transform == null)
            {
                Debug.LogWarning($"{name}: Multi-Aim Constraint без рига или цели, голова не будет следить за игроком.", this);
                _headLookRig = null;
                return;
            }

            _headLookTarget = aim.data.sourceObjects[0].transform;
            _headBone = aim.data.constrainedObject;
            _headLookRig.weight = 0f;
        }

        private void Update()
        {
            if (_headLookRig == null || _player == null) return;
            if (!_isLookingAtPlayer && _headLookRig.weight <= 0f) return;

            _headLookTarget.position = Vector3.SmoothDamp(_headLookTarget.position, _player.View.position,
                ref _headTargetVelocity, _headFollowSmoothTime);

            float step = _headTurnDuration > 0f ? Time.deltaTime / _headTurnDuration : 1f;
            _headLookRig.weight = Mathf.MoveTowards(_headLookRig.weight, _isLookingAtPlayer ? 1f : 0f, step);
        }

        public void OnEnterFocus()
        {
            // В фокусе PlayerInteraction не обновляет подсказку наведения, поэтому она висела бы поверх диалога;
            // после выхода из фокуса луч снова покажет её сам.
            if (HUDController.instance != null) HUDController.instance.DisableInteractionText();
            StartLookingAtPlayer();
            PlayIneractionSound();
            _onDialogueStarted?.Invoke();

            NightDialogueManager.Instance.StartDialogue(this, dialoguePages, dialogues, typeSound, () =>
            {
                if (triggerEventOnlyOnce && hasTriggeredEvent) return;

                onDialogueCompleted?.Invoke();
                hasTriggeredEvent = true;
            });
        }

        public void OnExitFocus()
        {
            _isLookingAtPlayer = false;
            NightDialogueManager.Instance.ForceEndDialogue();
            _onDialogueClosed?.Invoke();
        }

        private void StartLookingAtPlayer()
        {
            if (_headLookRig == null || _player == null) return;

            // Если голова уже отвернулась, цель стартует перед лицом, чтобы поворот шёл от текущего взгляда, а не рывком.
            if (_headLookRig.weight <= 0f)
            {
                _headLookTarget.position = _headBone.position + transform.forward * HEAD_TARGET_START_DISTANCE;
                _headTargetVelocity = Vector3.zero;
            }

            _isLookingAtPlayer = true;
        }

        public void PlayIneractionSound()
        {
            //TEST
            if (!interact_sound.IsNull)
            {
                if (play_once)
                {
                   _audioService.PlayFMODEvent(interact_sound);
                    play_once = false;
                }
            }
            //TEST
        }
    }
}
using UnityEngine;
using UnityEngine.Playables;

namespace NightCycle
{
    /// <summary>
    /// Пролог ночи «до бойни»: пока катсцена у Александра не сыграна, в холле горят все огни HallGuide
    /// и стоят лестницы, а объекты «после бойни» выключены. Катсцена переключает уровень в обычное
    /// ночное состояние и сохраняет это событием WorldEventSaver, после загрузки состояние ставится сразу.
    /// В сцене группа «после» и компонент HallGuide должны быть выключены: их Start не должен отработать до решения.
    /// </summary>
    [RequireComponent(typeof(WorldEventSaver))]
    public class NightPrologue : MonoBehaviour
    {
        /// <summary>Катсцена пролога. Её сигнал посередине вызывает CompleteCutscene.</summary>
        [SerializeField] private PlayableDirector _cutscene;

        /// <summary>Взаимодействие Александра, запускающее катсцену. После неё выключается, Александр остаётся декорацией.</summary>
        [SerializeField] private Interactable _trigger;

        /// <summary>Объекты «после бойни»: тела, кровь, статуи, руны, триггеры огней, квест. Включаются катсценой.</summary>
        [SerializeField] private GameObject _afterState;

        /// <summary>Огни и лестницы холла после пролога. До катсцены выключен, его огни горят все.</summary>
        [SerializeField] private HallGuide _hallGuide;

        /// <summary>Лестницы, которые стоят только до катсцены.</summary>
        [SerializeField] private GameObject[] _prologueStairs;

        /// <summary>Взаимодействия, которые работают только после катсцены (например, ворота KingBlockGate). До неё выключены.</summary>
        [SerializeField] private Interactable[] _afterInteractables;

        /// <summary>Замки, которые открываются после катсцены (например, створки двери вечной лестницы). До неё заперты так, как стоят в сцене.</summary>
        [SerializeField] private LockObject[] _afterUnlocks;

        private WorldEventSaver _saver;
        private bool _isPlaying;

        private void Awake()
        {
            _saver = GetComponent<WorldEventSaver>();
        }

        // Start, а не Awake: WorldEventSaver узнаёт о событии через SaveSystem, который приходит инъекцией.
        private void Start()
        {
            if (_saver.IsTriggered)
            {
                ApplyAfterState();
            }
            else
            {
                ApplyPrologueState();
            }
        }

        /// <summary>Запускает катсцену пролога. Вызывается из взаимодействия с Александром.</summary>
        public void PlayCutscene()
        {
            if (_isPlaying || _saver.IsTriggered)
            {
                return;
            }

            _isPlaying = true;
            DisableTrigger();
            _cutscene.Play();
        }

        /// <summary>Переключает уровень в состояние после пролога и сохраняет событие. Вызывается сигналом катсцены под затемнением.</summary>
        public void CompleteCutscene()
        {
            _saver.SaveEventState();
            ApplyAfterState();
        }

        private void ApplyPrologueState()
        {
            SetStairs(true);
            SetAfterInteractables(false);

            foreach (HallGuide.Step step in _hallGuide.steps)
            {
                LightFires(step.fires);
            }
            LightFires(_hallGuide.finalFires);

            foreach (Light light in _hallGuide.finalLights)
            {
                if (light != null) light.enabled = true;
            }
            if (_hallGuide.guideLight != null) _hallGuide.guideLight.enabled = true;
        }

        // HallGuide в своём Start сам гасит огни и ставит лестницы и барьеры по сохранённому прогрессу.
        private void ApplyAfterState()
        {
            SetStairs(false);
            SetAfterInteractables(true);
            DisableTrigger();

            foreach (LockObject lockObject in _afterUnlocks)
            {
                if (lockObject != null) lockObject.Unlock();
            }
            _afterState.SetActive(true);
            _hallGuide.enabled = true;
        }

        private void SetStairs(bool active)
        {
            foreach (GameObject stairs in _prologueStairs)
            {
                if (stairs != null) stairs.SetActive(active);
            }
        }

        private void SetAfterInteractables(bool active)
        {
            foreach (Interactable interactable in _afterInteractables)
            {
                if (interactable == null) continue;
                if (!active) HideOutline(interactable);
                interactable.enabled = active;
            }
        }

        private void DisableTrigger()
        {
            if (_trigger == null) return;
            HideOutline(_trigger);
            _trigger.enabled = false;
        }

        // Interactable гасит Outline в своём Start и только там узнаёт о нём, поэтому его DisableOutline до Start ничего не делает.
        // Выключенный до своего Start Interactable его уже не получит, и обводка горела бы постоянно.
        private static void HideOutline(Interactable interactable)
        {
            if (interactable.TryGetComponent(out Outline outline)) outline.enabled = false;
        }

        private static void LightFires(System.Collections.Generic.List<FireIgnition> fires)
        {
            foreach (FireIgnition fire in fires)
            {
                if (fire != null) fire.SetLit(true);
            }
        }
    }
}

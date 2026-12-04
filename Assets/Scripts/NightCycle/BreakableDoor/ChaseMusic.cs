using System.Collections;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace NightCycle
{
    /// <summary>
    /// Музыка погони Александра в HoM: отдельное FMOD-событие Chase music 3. Запускается сразу с петли погони;
    /// глобальный TrackIndex 4 держит её в петле, 5 (поимка) уводит в концовку.
    /// </summary>
    public class ChaseMusic : MonoBehaviour
    {
        private const string TrackParameter = "TrackIndex";
        private const float ChaseTrackIndex = 4f;
        private const int MillisecondsPerSecond = 1000;

        /// <summary>Событие музыки погони (Chase music 3).</summary>
        [SerializeField] private EventReference _event;
        /// <summary>Секунда таймлайна события, где начинается петля погони (маркер Chase). Вступление со стингерами пропускается.</summary>
        [SerializeField] private float _chaseStart = 30.24f;
        /// <summary>За сколько секунд громкость погони нарастает от тишины до полной. 0 — сразу полная.</summary>
        [SerializeField] private float _fadeInDuration = 2f;

        private EventInstance _instance;

        /// <summary>Сразу запускает зацикленный трек погони. Повторный вызов ничего не делает.</summary>
        public void Play()
        {
            if (_instance.isValid()) return;
            if (_event.IsNull)
            {
                Debug.LogError($"{nameof(ChaseMusic)} на {name}: не назначено событие.", this);
                return;
            }

            // Петля погони уходит в концовку, пока TrackIndex выше 4 (поимка ставит 5). У параметра в FMOD плавное
            // изменение, а глобальное значение переживает загрузку сохранения: без мгновенной установки после поимки
            // и загрузки он сползал бы с 5 через этот диапазон, и погоня сразу заканчивалась.
            RuntimeManager.StudioSystem.setParameterByName(TrackParameter, ChaseTrackIndex, true);
            _instance = RuntimeManager.CreateInstance(_event);
            _instance.setTimelinePosition(Mathf.RoundToInt(_chaseStart * MillisecondsPerSecond));
            if (_fadeInDuration > 0f) _instance.setVolume(0f);
            _instance.start();
            if (_fadeInDuration > 0f) StartCoroutine(FadeIn());
        }

        // Время без масштаба: пауза ставит timeScale = 0, а FMOD продолжает играть, и громкость должна расти дальше.
        private IEnumerator FadeIn()
        {
            for (float elapsed = 0f; elapsed < _fadeInDuration; elapsed += Time.unscaledDeltaTime)
            {
                _instance.setVolume(elapsed / _fadeInDuration);
                yield return null;
            }
            _instance.setVolume(1f);
        }

        // FMOD-экземпляр не привязан к сцене: без явной остановки погоня играла бы после выгрузки HoM.
        private void OnDestroy()
        {
            if (!_instance.isValid()) return;
            _instance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            _instance.release();
        }
    }
}

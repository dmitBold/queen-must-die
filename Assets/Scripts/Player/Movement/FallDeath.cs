using System.Collections;
using Core;
using FMODUnity;
using UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;

namespace NightCycle
{
    /// <summary>
    /// Смерть от падения: если Бет приземлилась, пролетев от верхней точки полёта не меньше заданной высоты,
    /// камера падает к полу и заваливает горизонт, экран темнеет и грузится последнее сохранение.
    /// Без сохранения текущая сцена перезапускается. Висит на корне префаба Player.
    /// </summary>
    public class FallDeath : MonoBehaviour
    {
        // Быстрее этого Бет падать не может: больший сдвиг за кадр — телепорт (MovePlayer, MatchView, петля лестницы).
        private const float MAX_FALL_SPEED = 50f;
        private const float TELEPORT_MARGIN = 1f;

        /// <summary>Минимальная смертельная высота падения от верхней точки полёта до приземления, м.</summary>
        [SerializeField, Min(0f)] private float _deadlyHeight = 9f;
        /// <summary>Длительность всей сцены смерти до загрузки чекпоинта, сек. Включает затемнение.</summary>
        [SerializeField, Min(0f)] private float _duration = 1.5f;
        /// <summary>За сколько секунд камера падает к полу и заваливается.</summary>
        [SerializeField, Min(0.01f)] private float _collapseDuration = 0.5f;
        /// <summary>Затемнение в конце сцены, сек. Должно быть не длиннее _duration.</summary>
        [SerializeField, Min(0f)] private float _fadeDuration = 0.5f;
        /// <summary>Высота камеры над полом после падения, м.</summary>
        [SerializeField, Min(0f)] private float _groundCameraHeight = 0.25f;
        /// <summary>Крен камеры после падения (горизонт заваливается набок), градусы.</summary>
        [SerializeField] private float _roll = 80f;
        /// <summary>Наклон камеры вниз после падения, градусы.</summary>
        [SerializeField] private float _pitch = 10f;
        /// <summary>Звук удара о землю. Пустое поле — без звука.</summary>
        [SerializeField] private EventReference _impactSound;

        [SerializeField] private CharacterController _characterController;
        [SerializeField] private PlayerStateController _playerStateController;
        [SerializeField] private FirstPersonController _player;

        private UIManager _uiManager;
        private SaveManager _saveManager;
        private SceneTransitionService _transitionService;

        private bool _wasGrounded = true;
        private float _peakY;
        private float _lastY;
        private bool _dead;

        [Inject]
        private void Construct(UIManager uiManager, SaveManager saveManager, SceneTransitionService transitionService)
        {
            _uiManager = uiManager;
            _saveManager = saveManager;
            _transitionService = transitionService;
        }

        private void Start()
        {
            _peakY = _lastY = transform.position.y;
        }

        private void Update()
        {
            if (_dead || _characterController == null) return;

            float y = transform.position.y;
            bool grounded = _characterController.isGrounded;

            if (Mathf.Abs(y - _lastY) > MAX_FALL_SPEED * Time.deltaTime + TELEPORT_MARGIN)
                _peakY = y;
            _lastY = y;

            if (!grounded)
            {
                if (_wasGrounded) _peakY = y;
                _peakY = Mathf.Max(_peakY, y);
            }
            else if (!_wasGrounded && _peakY - y >= _deadlyHeight && _playerStateController.CanMove())
            {
                Die();
            }

            _wasGrounded = grounded;
        }

        private void Die()
        {
            _dead = true;
            if (!_impactSound.IsNull)
                RuntimeManager.PlayOneShot(_impactSound, transform.position);
            StartCoroutine(DeathRoutine());
        }

        private IEnumerator DeathRoutine()
        {
            // Катсцена ставит Frozen: контроллер перестаёт крутить камеру, и ею можно управлять отсюда.
            _uiManager.BeginCutscene();

            Transform view = _player.View;
            Quaternion startRotation = view.localRotation;
            Quaternion endRotation = startRotation * Quaternion.Euler(_pitch, 0f, _roll);
            float feetY = _characterController.bounds.min.y;
            float drop = Mathf.Max(0f, view.position.y - (feetY + _groundCameraHeight));
            Vector3 startLocal = view.localPosition;
            bool fadeStarted = false;

            for (float time = 0f; time < _duration; time += Time.deltaTime)
            {
                // Резкое начало и мягкая остановка: тело валится, а не плавно садится.
                float k = Mathf.Clamp01(time / _collapseDuration);
                float collapse = 1f - (1f - k) * (1f - k);

                // FirstPersonController каждый кадр тянет высоту камеры к стойке (присед),
                // поэтому позу ставим заново каждый кадр, после его Update.
                view.localPosition = startLocal;
                view.position += Vector3.down * (drop * collapse);
                view.localRotation = Quaternion.Slerp(startRotation, endRotation, collapse);

                if (!fadeStarted && time >= _duration - _fadeDuration && FadeController.Instance != null)
                {
                    fadeStarted = true;
                    FadeController.Instance.FadeToBlack(_fadeDuration);
                }
                yield return null;
            }

            if (!_saveManager.LoadGame())
                _transitionService.TryBegin(SceneManager.GetActiveScene().name);
        }
    }
}

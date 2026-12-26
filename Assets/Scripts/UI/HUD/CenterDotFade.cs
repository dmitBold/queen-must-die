using DI;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace NightCycle
{
    [RequireComponent(typeof(Image))]
    public sealed class CenterDotFade : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float idleDelay = 2f;
        [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.4f;
        [SerializeField, Min(0.01f)] private float fadeInDuration = 0.2f;

        [Inject] private IPlayerProvider _players;

        private Image _image;
        private Sprite _dot;
        private float _enabledAt;
        private float _opacity;

        private void Awake()
        {
            _image = GetComponent<Image>();
            _dot = _image.sprite;
        }

        private void OnEnable()
        {
            _enabledAt = Time.time;
            _opacity = 1f;
            _image.canvasRenderer.SetAlpha(1f);
        }

        private void LateUpdate()
        {
            var player = _players.PlayerView;
            var controller = player != null ? player.FirstPersonController : null;
            float lastLook = controller != null ? controller.LastLookTime : 0f;
            bool idle = Time.time - Mathf.Max(_enabledAt, lastLook) >= idleDelay;
            float duration = idle ? fadeOutDuration : fadeInDuration;
            _opacity = Mathf.MoveTowards(_opacity, idle ? 0f : 1f, Time.deltaTime / duration);

            // Door interactions temporarily reuse the same Image.
            _image.canvasRenderer.SetAlpha(_image.sprite == _dot ? _opacity : 1f);
        }
    }
}

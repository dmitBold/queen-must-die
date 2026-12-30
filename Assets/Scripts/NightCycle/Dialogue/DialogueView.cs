using FMODUnity;
using TMPro;
using UnityEngine;

namespace Dialogue
{
    public class DialogueView : MonoBehaviour
    {
        [SerializeField] GameObject root;
        [SerializeField] TextMeshProUGUI text;
        [SerializeField] TextMeshProUGUI name_text;
        [SerializeField] public TypewriterEffect typewriter;
        [SerializeField] GameObject skipButton;
        [SerializeField] GameObject backButton;

        public void Show() => root.SetActive(true);
        public void Hide() => root.SetActive(false);

        public void PlayText(string[] contentPages)
        {
            typewriter.Play(text, contentPages);
        }

        public void SetSkipVisible(bool visible)
        {
            skipButton.SetActive(visible);
        }

        public void SetBackVisible(bool visible)
        {
            backButton.SetActive(visible);
        }

        public TypewriterEffect.SkipResult Skip()
        {
            return typewriter.Skip();
        }

        public bool canSkip()
        {
            return skipButton.activeInHierarchy;
        }

        public bool PointerOverSkip()
        {
            var canvas = skipButton.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)skipButton.transform, Input.mousePosition, camera);
        }

        public void set_name(string name)
        {
            name_text.text = name;
        }

        public void set_type_sound(EventReference _typeSound)
        {
            typewriter.typeSound = _typeSound;
        }

        public bool IsFinished => typewriter.IsFinished;
    }
}

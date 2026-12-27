using TMPro;
using UnityEngine;

namespace UI
{
    public class ItemTooltip : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI text;

        public void Show(string content, Vector3 position)
        {
            if (this == null || gameObject == null)
            {
                return;
            }
            text.text = content;
            transform.position = position;
            gameObject.SetActive(true);

            if (text.canvas == null) return;
            var canvas = (RectTransform)text.canvas.rootCanvas.transform;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(
                canvas, text.rectTransform.parent);
            var area = canvas.rect;
            const float padding = 12f;
            var offset = new Vector3(
                Mathf.Clamp(bounds.center.x, area.xMin + bounds.extents.x + padding,
                    area.xMax - bounds.extents.x - padding) - bounds.center.x,
                Mathf.Clamp(bounds.center.y, area.yMin + bounds.extents.y + padding,
                    area.yMax - bounds.extents.y - padding) - bounds.center.y);
            transform.position += canvas.TransformVector(offset);
        }

        public void Hide()
        {
            //test
            if (this == null) return;
            if (gameObject == null) return;
            //test

            gameObject.SetActive(false);
        }
    }
}

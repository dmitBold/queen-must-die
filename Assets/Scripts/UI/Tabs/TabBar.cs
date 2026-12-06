using System;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace UI
{
    /// <summary>
    /// Панель вкладок окна: ряд обычных кнопок в невидимой рамке. Кнопка открывает окно через UIManager.Open,
    /// поэтому все блокировки (загрузка, катсцена, пауза) работают как для хоткеев. Если кнопки не помещаются
    /// в рамку, появляются стрелки, листающие ряд на одну вкладку. Внешний вид кнопок и стрелок
    /// (спрайты, цвета, шрифты, переходы нажатия) настраивается на самих Button в префабе.
    /// </summary>
    public class TabBar : MonoBehaviour
    {
        /// <summary>
        /// Вкладка: кнопка и окно, которое она открывает.
        /// </summary>
        [Serializable]
        private class Tab
        {
            [Tooltip("Кнопка вкладки. Должна быть дочерним объектом Content.")]
            public Button button;

            [Tooltip("Окно, которое открывает кнопка. Ассет из Assets/Configs/UIScreens.")]
            public UIScreenId screenId;

            [Tooltip("Необязательный объект, включающийся, пока окно открыто (рамка, подсветка). Пусто — подсветки нет.")]
            public GameObject activeMarker;
        }

        // Допуск сравнения смещений в пикселях Canvas.
        private const float Epsilon = 0.5f;

        [Tooltip("Показывать панель вкладок в этом окне. Если выключено, объект панели скрывается при старте.")]
        [SerializeField] private bool showTabBar = true;

        [Tooltip("Вкладки слева направо. Порядок должен совпадать с порядком кнопок в Content.")]
        [SerializeField] private Tab[] tabs;

        [Header("Layout")]
        [Tooltip("Невидимая рамка с RectMask2D (без картинки). Всё, что выходит за неё, обрезается.")]
        [SerializeField] private RectTransform viewport;

        [Tooltip("Контейнер кнопок внутри Viewport: HorizontalLayoutGroup и ContentSizeFitter (Horizontal Fit — Preferred Size). " +
                 "Якорь и Pivot по X — слева (0).")]
        [SerializeField] private RectTransform content;

        [Header("Arrows")]
        [Tooltip("Кнопка-стрелка влево. Скрывается, когда ряд уже в начале.")]
        [SerializeField] private Button leftArrow;

        [Tooltip("Кнопка-стрелка вправо. Скрывается, когда ряд дошёл до конца.")]
        [SerializeField] private Button rightArrow;

        private UIManager _uiManager;
        private readonly Vector3[] _corners = new Vector3[4];

        [Inject]
        private void Construct(UIManager uiManager)
        {
            if (!showTabBar)
            {
                gameObject.SetActive(false);
                return;
            }

            _uiManager = uiManager;
            _uiManager.CurrentScreenChanged += OnCurrentScreenChanged;

            foreach (Tab tab in tabs)
            {
                if (tab.button == null || tab.screenId == null)
                {
                    Debug.LogError("[TabBar] У вкладки не назначена кнопка или UIScreenId.", this);
                    continue;
                }

                UIScreenId id = tab.screenId;
                tab.button.onClick.AddListener(() => _uiManager.Open(id));
            }

            if (leftArrow != null)
                leftArrow.onClick.AddListener(ScrollLeft);

            if (rightArrow != null)
                rightArrow.onClick.AddListener(ScrollRight);
        }

        private void OnEnable()
        {
            RefreshMarkers();
            Refresh();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled)
                Refresh();
        }

        private void OnDestroy()
        {
            if (_uiManager != null)
                _uiManager.CurrentScreenChanged -= OnCurrentScreenChanged;
        }

        private void OnCurrentScreenChanged(UIScreenId id)
        {
            RefreshMarkers();
        }

        private void RefreshMarkers()
        {
            if (_uiManager == null)
                return;

            foreach (Tab tab in tabs)
            {
                if (tab.activeMarker != null)
                    tab.activeMarker.SetActive(_uiManager.IsOpen(tab.screenId));
            }
        }

        private void ScrollLeft()
        {
            // Ближайшая вкладка, чей левый край левее текущего смещения.
            float offset = GetOffset();
            for (int i = tabs.Length - 1; i >= 0; i--)
            {
                float left = GetTabLeft(tabs[i]);
                if (left < offset - Epsilon)
                {
                    SetOffset(left);
                    return;
                }
            }

            SetOffset(0f);
        }

        private void ScrollRight()
        {
            // Ближайшая вкладка, чей левый край правее текущего смещения.
            float offset = GetOffset();
            for (int i = 0; i < tabs.Length; i++)
            {
                float left = GetTabLeft(tabs[i]);
                if (left > offset + Epsilon)
                {
                    SetOffset(left);
                    return;
                }
            }

            SetOffset(GetMaxOffset());
        }

        // Лэйаут перестраиваем сразу: размер Content нужен в этом же кадре, иначе стрелки покажут старое состояние.
        private void Refresh()
        {
            if (viewport == null || content == null)
                return;

            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            SetOffset(GetOffset());
        }

        private float GetOffset()
        {
            return -content.anchoredPosition.x;
        }

        private float GetMaxOffset()
        {
            return Mathf.Max(0f, content.rect.width - viewport.rect.width);
        }

        private void SetOffset(float offset)
        {
            float max = GetMaxOffset();
            offset = Mathf.Clamp(offset, 0f, max);
            content.anchoredPosition = new Vector2(-offset, content.anchoredPosition.y);

            if (leftArrow != null)
                leftArrow.gameObject.SetActive(offset > Epsilon);

            if (rightArrow != null)
                rightArrow.gameObject.SetActive(offset < max - Epsilon);
        }

        // Левый край кнопки в координатах Content, независимо от якорей и pivot кнопки.
        private float GetTabLeft(Tab tab)
        {
            if (tab.button == null)
                return 0f;

            ((RectTransform)tab.button.transform).GetWorldCorners(_corners);
            return content.InverseTransformPoint(_corners[0]).x - content.rect.xMin;
        }
    }
}


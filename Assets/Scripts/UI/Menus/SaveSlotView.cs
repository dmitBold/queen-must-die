using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Один слот в меню сохранений: превью, имя, дата и рамка выбора. Логики сохранения не содержит,
/// клики и данные приходят из SaveSlotMenu.
/// </summary>
public class SaveSlotView : MonoBehaviour
{
    [SerializeField] private Button _button;

    [Tooltip("Картинка превью. Preserve Aspect выключить: превью уже обрезано под пропорции слота.")]
    [SerializeField] private Image _previewImage;

    [Tooltip("Картинка пустого слота (например, чёрная полупрозрачная). Показывается и при отсутствии превью.")]
    [SerializeField] private Sprite _emptyPreview;

    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _dateText;

    [Tooltip("Объект-рамка, который включается у выбранного слота.")]
    [SerializeField] private GameObject _selectedFrame;

    [SerializeField] private string _emptyText = "Пусто";
    [SerializeField] private string _corruptedText = "Повреждено";
    [SerializeField] private string _dateFormat = "dd.MM.yyyy HH:mm";

    private Action<SaveSlotView> _onClick;
    private Texture2D _previewTexture;
    private Sprite _previewSprite;

    /// <summary>Id слота (имя файла сохранения).</summary>
    public string SlotId { get; private set; }

    /// <summary>Истина, если в слоте есть целое сохранение, которое можно загрузить.</summary>
    public bool CanLoad { get; private set; }

    /// <summary>Привязывает слот к id и имени. Безопасно вызывать повторно.</summary>
    public void Setup(string slotId, string displayName, Action<SaveSlotView> onClick)
    {
        SlotId = slotId;
        if (_nameText != null) _nameText.text = displayName;

        if (_button != null)
        {
            _button.onClick.RemoveListener(HandleClick);
            _button.onClick.AddListener(HandleClick);
        }

        _onClick = onClick;
    }

    /// <summary>Обновляет превью и дату по свежим данным слота.</summary>
    public void Refresh(SaveSystem.SlotInfo info)
    {
        CanLoad = info.CanLoad;
        ReleasePreview();

        if (_previewImage != null)
        {
            Sprite sprite = info.CanLoad ? LoadPreviewSprite(info.PreviewPath) : null;
            _previewImage.sprite = sprite != null ? sprite : _emptyPreview;
        }

        if (_dateText != null)
        {
            if (info.IsCorrupted) _dateText.text = _corruptedText;
            else if (!info.Exists) _dateText.text = _emptyText;
            else _dateText.text = info.SavedAtLocal.ToString(_dateFormat);
        }
    }

    public void SetSelected(bool selected)
    {
        if (_selectedFrame != null) _selectedFrame.SetActive(selected);
    }

    private void HandleClick()
    {
        _onClick?.Invoke(this);
    }

    private Sprite LoadPreviewSprite(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;

        try
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!texture.LoadImage(File.ReadAllBytes(path)))
            {
                Destroy(texture);
                return null;
            }

            _previewTexture = texture;
            _previewSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            return _previewSprite;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Не удалось прочитать превью слота '{SlotId}': {e.Message}");
            return null;
        }
    }

    // Текстура и спрайт создаются в рантайме, сами они не освободятся.
    private void ReleasePreview()
    {
        if (_previewSprite != null) Destroy(_previewSprite);
        if (_previewTexture != null) Destroy(_previewTexture);
        _previewSprite = null;
        _previewTexture = null;
    }

    private void OnDestroy()
    {
        if (_button != null) _button.onClick.RemoveListener(HandleClick);
        ReleasePreview();
    }
}

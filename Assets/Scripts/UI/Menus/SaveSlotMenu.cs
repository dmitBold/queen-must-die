using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

/// <summary>
/// Подменю слотов в паузе (по идее как подменю яркости, но без отдельной камеры). Показывает список слотов
/// и одну нижнюю кнопку: «Сохранить» или «Загрузить» в зависимости от режима. Закрывается кнопкой назад
/// и вместе с меню паузы (SettingsMenu.Close).
/// </summary>
public class SaveSlotMenu : MonoBehaviour
{
    /// <summary>Режим меню: какая кнопка паузы его открыла.</summary>
    public enum Mode
    {
        Save,
        Load
    }

    [Serializable]
    private class SlotEntry
    {
        [Tooltip("Id слота: имя файла сохранения. Не менять после выхода игры, иначе старые сохранения потеряются. Первый слот — autosave.")]
        public string slotId;

        [Tooltip("Название, которое видит игрок.")]
        public string displayName;

        public SaveSlotView view;
    }

    [Tooltip("Корневой объект панели слотов: включается при открытии меню. Может быть самим объектом со скриптом.")]
    [SerializeField] private GameObject _root;

    [Tooltip("Слоты сверху вниз. Первый — Autosaves (id autosave), остальные ручные.")]
    [SerializeField] private SlotEntry[] _slots;

    [SerializeField] private Button _actionButton;
    [SerializeField] private TMP_Text _actionLabel;
    [SerializeField] private string _saveLabel = "Сохранить";
    [SerializeField] private string _loadLabel = "Загрузить";

    private SaveManager _saveManager;
    private SaveSystem _saveSystem;

    private Mode _mode;
    private Action<bool> _setMenuHidden;
    private int _selected = -1;
    private bool _busy;
    private bool _initialized;

    [Inject]
    public void Construct(SaveManager saveManager, SaveSystem saveSystem)
    {
        _saveManager = saveManager;
        _saveSystem = saveSystem;
    }

    /// <summary>Открывает меню в нужном режиме.</summary>
    /// <param name="setMenuHidden">Прячет и возвращает окно паузы на время скриншота при сохранении.</param>
    public void Open(Mode mode, Action<bool> setMenuHidden)
    {
        if (_root == null || _slots == null)
        {
            Debug.LogError("[SaveSlotMenu] Не назначены Root или Slots.", this);
            return;
        }

        _mode = mode;
        _setMenuHidden = setMenuHidden;
        _selected = -1;
        _busy = false;

        EnsureInitialized();
        if (_actionLabel != null) _actionLabel.text = mode == Mode.Save ? _saveLabel : _loadLabel;

        _root.SetActive(true);
        RefreshAll();
        UpdateActionButton();
    }

    /// <summary>Скрывает меню и возвращает к меню паузы. Вызывается кнопкой назад и при закрытии паузы.</summary>
    public void Close()
    {
        if (_root != null) _root.SetActive(false);
    }

    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        for (int i = 0; i < _slots.Length; i++)
        {
            SlotEntry slot = _slots[i];
            if (slot.view == null || string.IsNullOrEmpty(slot.slotId))
            {
                Debug.LogError($"[SaveSlotMenu] Слот {i}: не назначены View или Slot Id.", this);
                continue;
            }

            string title = string.IsNullOrEmpty(slot.displayName) ? slot.slotId : slot.displayName;
            slot.view.Setup(slot.slotId, title, OnSlotClicked);
        }

        if (_actionButton != null) _actionButton.onClick.AddListener(OnActionClicked);
    }

    private void OnSlotClicked(SaveSlotView view)
    {
        if (_busy) return;

        _selected = -1;
        for (int i = 0; i < _slots.Length; i++)
        {
            bool isThis = _slots[i].view == view;
            if (isThis) _selected = i;
            if (_slots[i].view != null) _slots[i].view.SetSelected(isThis);
        }

        UpdateActionButton();
    }

    private void OnActionClicked()
    {
        if (_busy || _selected < 0) return;

        string slotId = _slots[_selected].slotId;
        _busy = true;
        UpdateActionButton();

        if (_mode == Mode.Save)
        {
            if (!_saveManager.SaveGameToSlot(slotId, _setMenuHidden, OnSaveCompleted))
            {
                _busy = false;
                UpdateActionButton();
            }
            return;
        }

        // При успешной загрузке кнопка остаётся заблокированной: сцена сменится и закроет паузу.
        if (!_saveManager.LoadGame(slotId))
        {
            _busy = false;
            RefreshAll();
            UpdateActionButton();
        }
    }

    private void OnSaveCompleted(bool success)
    {
        _busy = false;
        if (_root == null || !_root.activeInHierarchy) return;

        RefreshAll();
        UpdateActionButton();
    }

    private void RefreshAll()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            SlotEntry slot = _slots[i];
            if (slot.view == null || string.IsNullOrEmpty(slot.slotId)) continue;

            slot.view.Refresh(_saveSystem.GetSlotInfo(slot.slotId));
            slot.view.SetSelected(i == _selected);
        }
    }

    private void UpdateActionButton()
    {
        if (_actionButton == null) return;

        bool hasSelection = _selected >= 0 && _selected < _slots.Length && _slots[_selected].view != null;
        bool allowed = hasSelection && (_mode == Mode.Save || _slots[_selected].view.CanLoad);
        _actionButton.interactable = !_busy && allowed;
    }

    private void OnDestroy()
    {
        if (_actionButton != null) _actionButton.onClick.RemoveListener(OnActionClicked);
    }
}

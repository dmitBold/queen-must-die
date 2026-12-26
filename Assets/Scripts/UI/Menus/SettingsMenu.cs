using NUnit.Framework;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Zenject;
using Core;
using Inventory;
using NightCycle;
using UI;

public class SettingsMenu : MonoBehaviour, IUIScreen
{
    [Tooltip("Идентификатор окна настроек. В ассете включите IsPauseMenu: именно это окно открывает Esc.")]
    [SerializeField] private UIScreenId screenId;

    [Header("UI References")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Canvas rootCanvas;
    public Camera BrightnessCamera;
    [SerializeField] private Button brightnessConfirm;
    private System.Action _afterBrightness;
    private System.Action _refreshLanguage;

    [Header("Save/Load Buttons")]
    [SerializeField] private Button _loadButton;
    [SerializeField] private Button _saveButton;

    [SerializeField] private GameObject BrightnessRoot;
    [Tooltip("Canvas подменю яркости: прячется вместе с меню на время скриншота. Необязательно.")]
    [SerializeField] private Canvas _brightnessCanvas;

    [Header("Save Slots")]
    [Tooltip("Подменю слотов сохранения и загрузки. Закрывается вместе с паузой.")]
    [SerializeField] private SaveSlotMenu _saveSlotMenu;
    public TMP_Dropdown ResolutionDropdown;


    [Header("State")] 
    public bool isOpen = false;
    private bool isPaused = false;

    Resolution[] resolutions;

    private SaveManager _saveManager;

    [Header("Mouse Sensitivity")]
    [SerializeField] private Slider sensitivitySlider;
    private const string SensKey = "MouseSensitivity";
    public static event System.Action<float> OnSensitivityChanged;

    [Header("Retro Graphics")]
    [SerializeField] private Toggle retroToggle;
    [SerializeField] private UniversalRendererData rendererData;
    [SerializeField] private string retroFeatureName = "FullScreenPassRendererFeature";

    [Header("Sound")]
    [Tooltip("Основная страница настроек: скрывается, пока открыта страница звука.")]
    [SerializeField] private GameObject optionsPage;
    [Tooltip("Страница звука со слайдерами громкости и кнопкой возврата.")]
    [SerializeField] private GameObject soundPage;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;

    //ОБРАТНАЯ СВЯЗЬ
    [Header("ОБРАТНАЯ СВЯЗЬ")]
    [SerializeField] private string googleFormUrl = "https://docs.google.com/forms/d/1Nn2q9abYi95c9CWV0TD7RvaI60YyS-_33hocVDWieYM/edit#responses";
    public bool useGoogleForm = true;
    [SerializeField] private Toggle googleFormToggle;

    private UIManager _uiManager;
    private AudioService _audioService;

    [Inject]
    public void Construct(SaveManager saveManager, UIManager uiManager, AudioService audioService)
    {
        _saveManager = saveManager;
        _uiManager = uiManager;
        _audioService = audioService;
        uiManager.Register(this);
    }

    public UIScreenId Id => screenId;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UnlockButtons();
    }

    private void Start()
    {
        if (googleFormToggle != null)
        {
            useGoogleForm = googleFormToggle.isOn;
        }

        brightnessConfirm.onClick.AddListener(ConfirmBrightness);
        SetupLanguage();
        SetUPResolution();

        // 1. Инициализация чувствительности
        float savedSens = PlayerPrefs.GetFloat(SensKey, 1.0f);
        sensitivitySlider.value = savedSens;
        sensitivitySlider.onValueChanged.AddListener(SetSensitivity);

        // 2. Инициализация ретро-шейдера
        bool isRetroOn = PlayerPrefs.GetInt("RetroShader", 1) == 1;
        retroToggle.isOn = isRetroOn;
        SetRetroEffect(isRetroOn);
        retroToggle.onValueChanged.AddListener(SetRetroEffect);

        musicSlider.value = _audioService.MusicVolume;
        musicSlider.onValueChanged.AddListener(_audioService.SetMusicVolume);
        sfxSlider.value = _audioService.SfxVolume;
        sfxSlider.onValueChanged.AddListener(_audioService.SetSfxVolume);
    }

    /// <summary>
    /// Открывает страницу звука вместо основной страницы. Вызывается кнопкой «Звук».
    /// </summary>
    public void OpenSoundPage()
    {
        optionsPage.SetActive(false);
        soundPage.SetActive(true);
    }

    /// <summary>
    /// Возвращает на основную страницу настроек. Вызывается кнопкой возврата на странице звука.
    /// </summary>
    public void CloseSoundPage()
    {
        soundPage.SetActive(false);
        optionsPage.SetActive(true);
    }

    public void SetSensitivity(float value)
    {
        PlayerPrefs.SetFloat(SensKey, value);
        OnSensitivityChanged?.Invoke(value);
    }

    public void SetRetroEffect(bool isOn)
    {
        PlayerPrefs.SetInt("RetroShader", isOn ? 1 : 0);

        if (rendererData != null)
        {
            var feature = rendererData.rendererFeatures.Find(f => f.name == retroFeatureName);
            if (feature != null)
            {
                feature.SetActive(isOn);
            }
            else
            {
                Debug.LogWarning($"Render feature {retroFeatureName} не найдена!");
            }
        }
    }
    private void OnDestroy()
    {
        GameLanguage.Changed -= _refreshLanguage;
        sensitivitySlider.onValueChanged.RemoveListener(SetSensitivity);
        retroToggle.onValueChanged.RemoveListener(SetRetroEffect);
        musicSlider.onValueChanged.RemoveListener(_audioService.SetMusicVolume);
        sfxSlider.onValueChanged.RemoveListener(_audioService.SetSfxVolume);
    }

    public void OpenInitialBrightness(System.Action onConfirmed)
    {
        _afterBrightness = onConfirmed;
        panel.SetActive(false);
        BrightnessCamera.gameObject.SetActive(true);
        BrightnessRoot.SetActive(true);
    }

    private void ConfirmBrightness()
    {
        PlayerPrefs.Save();
        BrightnessRoot.SetActive(false);
        BrightnessCamera.gameObject.SetActive(false);
        var next = _afterBrightness;
        _afterBrightness = null;
        if (next == null) panel.SetActive(true);
        else next();
    }

    private void SetupLanguage()
    {
        var labels = new Dictionary<Text, string>();
        foreach (var label in optionsPage.GetComponentsInChildren<Text>(true))
            labels[label] = label.text;

        void RefreshLabels()
        {
            foreach (var pair in labels)
                pair.Key.text = GameLanguage.Translate(pair.Value);
        }

        var dropdown = Instantiate(ResolutionDropdown, optionsPage.transform);
        dropdown.name = "LanguageDropdown";
        // Replace the cloned persistent SetResolution callback before changing options.
        dropdown.onValueChanged = new TMP_Dropdown.DropdownEvent();
        ((RectTransform)dropdown.transform).anchoredPosition = new Vector2(151, -255);
        dropdown.ClearOptions();
        dropdown.AddOptions(new List<string> { "\u0420\u0443\u0441\u0441\u043a\u0438\u0439", "English" });
        dropdown.onValueChanged.AddListener(GameLanguage.Select);

        var title = Instantiate(dropdown.captionText, optionsPage.transform);
        title.name = "LanguageLabel";
        title.rectTransform.anchorMin = title.rectTransform.anchorMax = Vector2.one * .5f;
        title.rectTransform.sizeDelta = new Vector2(260, 64);
        title.rectTransform.anchoredPosition = new Vector2(-151, -255);
        title.alignment = TextAlignmentOptions.Center;
        title.text = "\u042f\u0417\u042b\u041a";
        GameLanguage.Bind(title);
        _refreshLanguage = () =>
        {
            dropdown.SetValueWithoutNotify(GameLanguage.English ? 1 : 0);
            dropdown.RefreshShownValue();
            RefreshLabels();
        };
        GameLanguage.Changed += _refreshLanguage;
        _refreshLanguage();
    }

    public void SetUPResolution()
    {
        int CurrentResolutionIndex = 0;

        resolutions = Screen.resolutions;

        ResolutionDropdown.ClearOptions();

        List<string> options = new List<string>();

        for (int i = 0; i < resolutions.Length; i++)
        {
            string option = resolutions[i].width + "x" + resolutions[i].height;
            options.Add(option);

            if (resolutions[i].width == Screen.currentResolution.width &&
                resolutions[i].height == Screen.currentResolution.height)
            {
                CurrentResolutionIndex = i;
            }
        }

        ResolutionDropdown.AddOptions(options);
        ResolutionDropdown.value = CurrentResolutionIndex;
        ResolutionDropdown.RefreshShownValue();
    }

    public void SetResolution(int resolutionIndex)
    {
        Resolution resolution = resolutions[resolutionIndex];

        Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreen);
    }

    public void DisableRootCanvas()
    {
        rootCanvas.gameObject.SetActive(false);
    }

    public void EnableRootCanvas()
    {
        rootCanvas.gameObject.SetActive(true);
    }

    public void Open()
    {
        isOpen = true;
        panel.SetActive(true);
        PauseGame();
    }

    public void Close()
    {
        isOpen = false;
        panel.SetActive(false);
        BrightnessRoot.SetActive(false);
        if (_saveSlotMenu != null) _saveSlotMenu.Close();
        CloseSoundPage();
        BrightnessCamera.gameObject.SetActive(false);
        ResumeGame();
    }

    /// <summary>
    /// Оставлен для кнопок в сцене, назначенных через UnityEvent: делегирует UIManager.
    /// </summary>
    public void Toggle()
    {
        _uiManager.Toggle(screenId);
    }

    public void SetFullScreen(bool isFullScreen)
    {
        Screen.fullScreen = isFullScreen;
    }

    public void SetURL(bool useURL)
    {
        useGoogleForm = useURL;
    }

    public void QuitGame()
    {
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        if (!string.IsNullOrEmpty(googleFormUrl) && useGoogleForm)
        {
            Application.OpenURL(googleFormUrl);
        }
        Application.Quit();
#endif
    }

    /// <summary>Кнопка «Сохранить» паузы: открывает меню слотов в режиме сохранения.</summary>
    public void OpenSaveMenu()
    {
        OpenSlotMenu(SaveSlotMenu.Mode.Save);
    }

    /// <summary>Кнопка «Загрузить» паузы: открывает меню слотов в режиме загрузки.</summary>
    public void OpenLoadMenu()
    {
        OpenSlotMenu(SaveSlotMenu.Mode.Load);
    }

    /// <summary>Кнопка «Назад» в меню слотов: закрывает его и возвращает к меню паузы.</summary>
    public void CloseSaveMenu()
    {
        if (_saveSlotMenu != null) _saveSlotMenu.Close();
    }

    /// <summary>Выход из игры без сохранения. Чтобы вернуть «Сохранить и выйти», достаточно вызвать _saveManager.SaveGame() перед QuitGame().</summary>
    public void ExitGame()
    {
        LockButtons();
        QuitGame();
    }

    private void OpenSlotMenu(SaveSlotMenu.Mode mode)
    {
        if (_saveSlotMenu == null)
        {
            Debug.LogError("[SettingsMenu] Не назначено меню слотов (Save Slot Menu).", this);
            return;
        }

        _saveSlotMenu.Open(mode, SetMenuHidden);
    }

    // Временно прячет меню паузы на кад скриншота. Обычный Canvas.enabled, а не SetActive: объекты не деактивируются и состояние не теряется.
    private void SetMenuHidden(bool hidden)
    {
        if (rootCanvas != null) rootCanvas.enabled = !hidden;
        if (_brightnessCanvas != null) _brightnessCanvas.enabled = !hidden;
    }

    private void LockButtons()
    {
        if (_loadButton != null) _loadButton.interactable = false;
        if (_saveButton != null) _saveButton.interactable = false;
    }

    private void UnlockButtons()
    {
        if (_loadButton != null) _loadButton.interactable = true;
        if (_saveButton != null) _saveButton.interactable = true;
    }

    void PauseGame()
    {
        isPaused = true;
        Time.timeScale = 0f;
    }

    void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = 1f;
    }

}

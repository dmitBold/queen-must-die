using Core;
using DI;
using Inventory;
using NightCycle;
using System.Collections;
using System.Collections.Generic;
using UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Zenject;
using Zenject.SpaceFighter;

public class SaveManager : MonoBehaviour
{
    // Имя ночной сцены до переименования в King Block(Night 1): оно осталось в старых сохранениях.
    private const string LegacyNightSceneName = "NightCycle";

    //[Inject] private DiContainer _container;
    [Inject] private IPlayerProvider _playerProvider;
    [Inject] private SceneTransitionService _transitionService;
    [Inject] private SaveSystem _saveSystem;
    [Inject] private InventoryManager _inventoryManager;
    [Inject] private QuestManager _questManager;
    [Inject] private WorldState _worldState;
    [Inject] private UIManager _uiManager;

    [Inject] private IFlashlightProvider _flashlightProvider;

    private bool _isProcessing = false;

    [Header("Slots")]
    [Tooltip("Какой слот грузит LoadGame() без аргумента (смерть, SaveLoadBridge): выключено — последний использованный (запасной — Autosaves), включено — всегда Autosaves.")]
    [SerializeField] private bool _alwaysLoadAutosave;

    [Header("Slot Preview")]
    [Tooltip("Отношение ширины к высоте превью. Должно совпадать с пропорциями картинки слота в меню: кадр обрезается по центру под него.")]
    [SerializeField] private float _previewAspect = 3.2f;

    [Tooltip("Ширина превью в пикселях, высота считается по пропорциям.")]
    [SerializeField] private int _previewWidth = 480;

    [Range(1, 100)]
    [SerializeField] private int _previewJpgQuality = 75;

    // Пока идёт ожидание конца кадра для скриншота, второй захват не запускаем.
    private bool _captureInProgress;

    // Метка «эссенция неизвестна» в SaveData.Essence: при загрузке не применяется.
    private const float UnknownEssence = -1f;

    [System.Serializable]
    public struct SaveData
    {
        public AudienceProgress audience;
        public float posX;
        public float posY;
        public float posZ;
        public string currentSceneName;
        public List<SavedItem> savedInventory;
        public List<SavedQuest> savedQuests;
        public WorldState.WorldStateSaveData savedWorldState;
        public List<string> triggeredWorldEvents;
        public List<string> savedNotes;
        public float rotX;
        public float rotY;
        public float rotZ;
        public float rotW;
        public float Essence;
        /// <summary>Время сохранения в UTC (ISO 8601). У сохранений старой версии пустое: тогда берётся время записи файла.</summary>
        public string savedAtUtc;
        //public bool isLightOn;
    }

    [System.Serializable]
    public struct SavedItem
    {
        public string itemId;
        public int amount;

        public SavedItem(string id, int count)
        {
            itemId = id;
            amount = count;
        }
    }

    [System.Serializable]
    public struct SavedQuest
    {
        public string questId;
        public int currentStageIndex;
        public bool isCompleted;

        public SavedQuest(string id, int stageIndex, bool completed)
        {
            questId = id;
            currentStageIndex = stageIndex;
            isCompleted = completed;
        }
    }

    public DayCycleController Audience { get; set; }
    public AudienceProgress PendingAudience { get; private set; }

    public AudienceProgress TakeAudience()
    {
        var pending = PendingAudience;
        PendingAudience = null;
        return pending;
    }

    private void OnEnable()
    {
        // Подписываемся на событие завершения загрузки сцены
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        // отписываемся, чтобы избежать утечек памяти
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Сцена загрузилась - снимаем блокировку логики
        _isProcessing = false;

        if (_saveSystem.HasLoadedData)
        {
            var player = _playerProvider.CurrentPlayer;
            if (player != null)
            {
                player.Position = new Vector3(_saveSystem.CurrentData.posX, _saveSystem.CurrentData.posY, _saveSystem.CurrentData.posZ);
                player.Rotation = new Quaternion(_saveSystem.CurrentData.rotX, _saveSystem.CurrentData.rotY, _saveSystem.CurrentData.rotZ, _saveSystem.CurrentData.rotW);
            }
            // _saveSystem.ClearLoadedFlag();
        }
    }

#if QMD_DEBUG_KEYS
    private void Update()
    {
        if (Keyboard.current == null) return;
        if (Keyboard.current.numpad1Key.wasPressedThisFrame)
        {
            SaveGame();
        }
        if (Keyboard.current.numpad0Key.wasPressedThisFrame)
        {
            LoadGame();
        }
    }
#endif

    /// <summary>Пишет автосохранение в слот Autosaves. Скриншот снимается в том же кадре без скрытия интерфейса, чтобы геймплей не мигал.</summary>
    public void SaveGame()
    {
        if (!WriteSave(SaveSystem.AutosaveSlotId)) return;
        StartPreviewCapture(SaveSystem.AutosaveSlotId, false, null, null);
    }

    /// <summary>
    /// Ручное сохранение в слот из меню паузы. Данные пишутся сразу, потом интерфейс на кадр прячется и снимается превью.
    /// Возвращает false, если сохранение не началось. Иначе onCompleted(bool) вызывается после снятия превью.
    /// </summary>
    /// <param name="setMenuHidden">Прячет и возвращает меню паузы на время скриншота.</param>
    public bool SaveGameToSlot(string slotId, System.Action<bool> setMenuHidden, System.Action<bool> onCompleted)
    {
        if (_captureInProgress || string.IsNullOrEmpty(slotId)) return false;
        if (!WriteSave(slotId)) return false;
        return StartPreviewCapture(slotId, true, setMenuHidden, onCompleted);
    }

    private bool WriteSave(string slotId)
    {
        if (_isProcessing || _transitionService.IsTransitioning) return false;
        _isProcessing = true;

        SaveData data = new SaveData();
        data.audience = Audience != null ? Audience.Capture() : PendingAudience;

        //var player = _container.TryResolve<Player>();
        var player = _playerProvider.CurrentPlayer;
        if (player != null)
        {
            data.posX = player.Position.x;
            data.posY = player.Position.y;
            data.posZ = player.Position.z;
            data.rotX = player.Rotation.x;
            data.rotY = player.Rotation.y;
            data.rotZ = player.Rotation.z;
            data.rotW = player.Rotation.w;
        }

        /*if(_flashlight != null)
        {
            data.isLightOn = _flashlight.IsActive();
        }
        else
        {
            Debug.Log("FLASHLIGHT_SAVE_IS_NULL");
        }*/
        var fl = _flashlightProvider.Current;
        if (fl != null)
        {
            data.Essence = fl.GetEssense();
        }
        else if (_flashlightProvider.PendingEssence.HasValue)
        {
            // Фонаря в сцене нет (день): берём эссенцию, перенесённую из прошлой сцены, иначе сохранение днём обнулило бы её.
            data.Essence = _flashlightProvider.PendingEssence.Value;
        }
        else
        {
            data.Essence = UnknownEssence;
        }

        string unitySceneName = SceneManager.GetActiveScene().name;
        // Во время сборки (замки, пьедесталы) активна аддитивная AssemblyScene, а колбэк завершения
        // сборки может сохранять игру. Пишем сцену, в которой стоит игрок: AssemblyScene при загрузке — пустая сцена без игрока.
        if (unitySceneName == SceneNames.Assembly && _playerProvider.PlayerView != null)
        {
            unitySceneName = _playerProvider.PlayerView.gameObject.scene.name;
        }
        GameScene currentScene = GetGameSceneEnum(unitySceneName);
        data.currentSceneName = SceneNames.GetName(currentScene);

        data.savedInventory = _inventoryManager.GetInventorySaveData();

        data.savedQuests = _questManager.GetQuestSaveData();

        data.savedWorldState = _worldState.GetSaveData();

        data.triggeredWorldEvents = new List<string>(_saveSystem.SessionTriggeredEvents);
        data.savedNotes = new List<string>(_saveSystem.SessionNoteIds);

        data.savedAtUtc = System.DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture);

        try
        {
            _saveSystem.Save(data, slotId);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Не удалось записать слот '{slotId}': {e.Message}");
            return false;
        }
        finally
        {
            _isProcessing = false;
        }

        // Старое превью принадлежит прошлому сохранению: если новое не снимется, пусть слот лучше будет без картинки.
        _saveSystem.DeletePreview(slotId);
        return true;
    }

    public bool CanContinue => !string.IsNullOrEmpty(ResolveDefaultLoadSlot());

    /// <summary>Загружает слот по правилу: последний использованный (или всегда Autosaves, если включено в инспекторе).</summary>
    public bool LoadGame()
    {
        return LoadGame(ResolveDefaultLoadSlot());
    }

    /// <summary>Загружает указанный слот. Возвращает false, если слота нет, он повреждён или переход уже идёт.</summary>
    public bool LoadGame(string slotId)
    {
        if (string.IsNullOrEmpty(slotId))
        {
            Debug.LogWarning("Save file not found!");
            return false;
        }

        if (_isProcessing || _captureInProgress || _transitionService.IsTransitioning) return false;
        _isProcessing = true;

        if (_saveSystem.Load(slotId))
        {
            // Сохранения, сделанные во время сборки до исправления, указывают на AssemblyScene: вместо неё грузим ночь.
            string sceneToLoad = _saveSystem.CurrentData.currentSceneName;
            if (sceneToLoad == SceneNames.Assembly || sceneToLoad == LegacyNightSceneName)
            {
                sceneToLoad = SceneNames.Night;
            }

            if (!_transitionService.TryBegin(sceneToLoad))
            {
                _isProcessing = false;
                return false;
            }

            var fl = _flashlightProvider.Current;
            if (_saveSystem.CurrentData.Essence < 0f)
            {
                // Эссенция неизвестна (сохранение днём до первой ночи): фонарь остаётся со значением по умолчанию.
            }
            else if (fl != null)
            {
                fl.SetEssense(_saveSystem.CurrentData.Essence);
            }
            else
            {
                // игрока в сцене нет — отложим, применится в PlayerInstaller
                _flashlightProvider.PendingEssence = _saveSystem.CurrentData.Essence;
            }

            if (_saveSystem.CurrentData.savedInventory != null)
            {
                _inventoryManager.LoadInventoryData(_saveSystem.CurrentData.savedInventory);
            }

            if (_saveSystem.CurrentData.savedQuests != null)
            {
                _questManager.LoadQuestData(_saveSystem.CurrentData.savedQuests);
            }

            PendingAudience = _saveSystem.CurrentData.audience;
            _worldState.LoadSaveData(_saveSystem.CurrentData.savedWorldState);

            return true;
        }
        else
        {
            Debug.LogWarning("Save file not found!");
            _isProcessing = false;
            return false;
        }
    }

    private string ResolveDefaultLoadSlot()
    {
        string last = _saveSystem.LastUsedSlotId;
        if (!_alwaysLoadAutosave && !string.IsNullOrEmpty(last) && _saveSystem.GetSlotInfo(last).CanLoad) return last;
        if (_saveSystem.GetSlotInfo(SaveSystem.AutosaveSlotId).CanLoad) return SaveSystem.AutosaveSlotId;
        return _saveSystem.GetNewestSlotId();
    }

    private bool StartPreviewCapture(string slotId, bool hideUi, System.Action<bool> setMenuHidden, System.Action<bool> onCompleted)
    {
        // Для автосохранения при занятом захвате JSON уже записан, пропускается только картинка.
        if (_captureInProgress) return false;
        StartCoroutine(CapturePreview(slotId, hideUi, setMenuHidden, onCompleted));
        return true;
    }

    // Корутина на SaveManager из ProjectContext переживает смену сцен. WaitForEndOfFrame зависит от кадров, а не от
    // Time.timeScale, поэтому работает и на паузе. WaitForSeconds здесь использовать нельзя: при timeScale = 0 он не вернётся.
    private IEnumerator CapturePreview(string slotId, bool hideUi, System.Action<bool> setMenuHidden, System.Action<bool> onCompleted)
    {
        _captureInProgress = true;
        byte[] jpg = null;

        try
        {
            if (hideUi)
            {
                // Мигание меню паузы на кадр: цена чистого превью. Прицел и HUD прячутся штатным UIManager.HideAll.
                _uiManager.HideAll(this);
                setMenuHidden?.Invoke(true);
                // Кадр без интерфейса должен успеть отрисоваться до захвата.
                yield return null;
            }

            yield return new WaitForEndOfFrame();

            // Если за это время началась загрузка сцены, на экране уже не игра.
            if (!_transitionService.IsTransitioning)
            {
                jpg = EncodePreview();
            }
        }
        finally
        {
            if (hideUi)
            {
                setMenuHidden?.Invoke(false);
                _uiManager.ShowAll(this);
            }

            _captureInProgress = false;
        }

        bool saved = false;
        if (jpg != null)
        {
            try
            {
                _saveSystem.SavePreview(slotId, jpg);
                saved = true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Не удалось записать превью слота '{slotId}': {e.Message}");
            }
        }

        onCompleted?.Invoke(saved);
    }

    // Кадр обрезается по центру под пропорции слота и сжимается через RenderTexture: полный скриншот не хранится.
    private byte[] EncodePreview()
    {
        Texture2D screen = null;
        Texture2D result = null;
        RenderTexture target = null;
        RenderTexture previousActive = RenderTexture.active;

        try
        {
            screen = ScreenCapture.CaptureScreenshotAsTexture();
            if (screen == null) return null;

            float aspect = Mathf.Max(0.1f, _previewAspect);
            int outWidth = Mathf.Max(16, _previewWidth);
            int outHeight = Mathf.Max(16, Mathf.RoundToInt(outWidth / aspect));

            float cropWidth = screen.width;
            float cropHeight = screen.height;
            if ((float)screen.width / screen.height > aspect) cropWidth = screen.height * aspect;
            else cropHeight = screen.width / aspect;

            var scale = new Vector2(cropWidth / screen.width, cropHeight / screen.height);
            var offset = new Vector2((1f - scale.x) * 0.5f, (1f - scale.y) * 0.5f);

            target = RenderTexture.GetTemporary(outWidth, outHeight, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(screen, target, scale, offset);

            RenderTexture.active = target;
            result = new Texture2D(outWidth, outHeight, TextureFormat.RGB24, false);
            result.ReadPixels(new Rect(0, 0, outWidth, outHeight), 0, 0);
            return result.EncodeToJPG(_previewJpgQuality);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"Не удалось снять превью сохранения: {e.Message}");
            return null;
        }
        finally
        {
            RenderTexture.active = previousActive;
            if (target != null) RenderTexture.ReleaseTemporary(target);
            if (screen != null) Destroy(screen);
            if (result != null) Destroy(result);
        }
    }

    private GameScene GetGameSceneEnum(string sceneName)
    {
        switch (sceneName)
        {
            case SceneNames.Night: return GameScene.Night;
            case SceneNames.Day: return GameScene.Day;
            case SceneNames.Memories1: return GameScene.Memories1;
            case SceneNames.HoM: return GameScene.HoM;
            case SceneNames.MainMenu: return GameScene.MainMenu;
            case SceneNames.Assembly: return GameScene.Assembly;
            case SceneNames.IntroDialog: return GameScene.IntroDialog;
            case SceneNames.IntroDialogue2: return GameScene.IntroDialogue2;
            case SceneNames.Throne: return GameScene.Throne;
            case SceneNames.Night1_final: return GameScene.Night1_final;
            case SceneNames.Night1_outro: return GameScene.Night1_outro;
            case SceneNames.Library: return GameScene.Library;
            case SceneNames.Office: return GameScene.Office;
            case SceneNames.KingBlockDay: return GameScene.KingBlockDay;
            case SceneNames.CaveDay1: return GameScene.CaveDay1;
            default: return GameScene.Night;
        }
    }
}

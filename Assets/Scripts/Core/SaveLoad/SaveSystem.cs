using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public class SaveSystem
{
    /// <summary>Id слота автосохранений: в него пишут чекпоинты, AutoSaveOnStart и SaveLoadBridge.</summary>
    public const string AutosaveSlotId = "autosave";

    private const string SavesFolderName = "Saves";
    private const string LegacySaveFileName = "save.json";
    private const string SaveExtension = ".json";
    private const string PreviewExtension = ".jpg";
    private const string TempExtension = ".tmp";

    /// <summary>Сведения о слоте для списка в меню: читаются без применения сохранения.</summary>
    public struct SlotInfo
    {
        public bool Exists;
        public bool IsCorrupted;
        public DateTime SavedAtLocal;
        /// <summary>Путь к файлу превью или null, если превью нет.</summary>
        public string PreviewPath;

        public bool CanLoad => Exists && !IsCorrupted;
    }

    public SaveManager.SaveData CurrentData { get; private set; }
    public bool HasLoadedData { get; private set; }

    /// <summary>Слот, в который последним писали или из которого последним грузили в этом запуске. Null, если ещё не было.</summary>
    public string LastUsedSlotId { get; private set; }

    public HashSet<string> SessionTriggeredEvents { get; private set; } = new HashSet<string>();

    // Id собранных записок (DayNoteData.id), порядок сохраняется
    public List<string> SessionNoteIds { get; private set; } = new List<string>();

    private readonly string _saveDirectory;

    public SaveSystem()
    {
        _saveDirectory = Path.Combine(Application.persistentDataPath, SavesFolderName);
        Directory.CreateDirectory(_saveDirectory);
        MigrateLegacySave();
    }

    /// <summary>Записывает сохранение в слот. Пишет через временный файл, чтобы сбой посреди записи не испортил прежний слот.</summary>
    public void Save(SaveManager.SaveData data, string slotId)
    {
        string path = GetSlotPath(slotId);
        string tempPath = path + TempExtension;

        File.WriteAllText(tempPath, JsonUtility.ToJson(data, true));
        if (File.Exists(path)) File.Replace(tempPath, path, null);
        else File.Move(tempPath, path);

        CurrentData = data;
        LastUsedSlotId = slotId;
    }

    public bool Load(string slotId)
    {
        if (!TryReadData(slotId, out SaveManager.SaveData data, out _)) return false;

        CurrentData = data;

        SessionTriggeredEvents = new HashSet<string>(CurrentData.triggeredWorldEvents ?? new List<string>());
        SessionNoteIds = new List<string>(CurrentData.savedNotes ?? new List<string>());

        HasLoadedData = true;
        LastUsedSlotId = slotId;
        return true;
    }

    /// <summary>Читает сведения о слоте. Повреждённый файл не бросает исключение, а помечается IsCorrupted.</summary>
    public SlotInfo GetSlotInfo(string slotId)
    {
        var info = new SlotInfo();
        string path = GetSlotPath(slotId);
        if (!File.Exists(path)) return info;

        info.Exists = true;
        if (!TryReadData(slotId, out SaveManager.SaveData data, out _))
        {
            info.IsCorrupted = true;
            return info;
        }

        if (!string.IsNullOrEmpty(data.savedAtUtc) &&
            DateTime.TryParse(data.savedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsed))
        {
            info.SavedAtLocal = parsed.ToLocalTime();
        }
        else
        {
            // Сохранение из старой версии без даты: берём время записи файла.
            info.SavedAtLocal = File.GetLastWriteTime(path);
        }

        string previewPath = GetPreviewPath(slotId);
        if (File.Exists(previewPath)) info.PreviewPath = previewPath;
        return info;
    }

    /// <summary>Самый свежий доступный для загрузки слот или null.</summary>
    public string GetNewestSlotId()
    {
        string newest = null;
        DateTime newestTime = DateTime.MinValue;
        foreach (string file in Directory.GetFiles(_saveDirectory, "*" + SaveExtension))
        {
            DateTime time = File.GetLastWriteTimeUtc(file);
            if (newest == null || time > newestTime)
            {
                string slot = Path.GetFileNameWithoutExtension(file);
                if (!GetSlotInfo(slot).CanLoad) continue;
                newest = slot;
                newestTime = time;
            }
        }
        return newest;
    }

    public void SavePreview(string slotId, byte[] jpg)
    {
        File.WriteAllBytes(GetPreviewPath(slotId), jpg);
    }

    public void DeletePreview(string slotId)
    {
        try
        {
            string path = GetPreviewPath(slotId);
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Не удалось удалить превью слота '{slotId}': {e.Message}");
        }
    }

    public void ClearLoadedFlag()
    {
        HasLoadedData = false;
    }

    public void RegisterNote(string noteId)
    {
        if (string.IsNullOrEmpty(noteId) || SessionNoteIds.Contains(noteId)) return;
        SessionNoteIds.Add(noteId);
    }

    public void RegisterEvent(string eventId)
    {
        SessionTriggeredEvents.Add(eventId);
    }

    public void RemoveEvent(string eventId)
    {
        SessionTriggeredEvents.Remove(eventId);
    }

    private bool TryReadData(string slotId, out SaveManager.SaveData data, out bool corrupted)
    {
        data = default;
        corrupted = false;

        string path = GetSlotPath(slotId);
        if (!File.Exists(path)) return false;

        try
        {
            data = JsonUtility.FromJson<SaveManager.SaveData>(File.ReadAllText(path));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Слот '{slotId}' повреждён: {e.Message}");
            corrupted = true;
            return false;
        }

        // Пустое имя сцены значит, что JSON прочитался в пустую структуру.
        if (string.IsNullOrEmpty(data.currentSceneName))
        {
            Debug.LogWarning($"Слот '{slotId}' повреждён: нет имени сцены.");
            corrupted = true;
            return false;
        }

        return true;
    }

    private string GetSlotPath(string slotId) => Path.Combine(_saveDirectory, SanitizeId(slotId) + SaveExtension);

    private string GetPreviewPath(string slotId) => Path.Combine(_saveDirectory, SanitizeId(slotId) + PreviewExtension);

    private static string SanitizeId(string slotId)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            slotId = slotId.Replace(c, '_');
        return slotId;
    }

    /// <summary>Старый единственный save.json становится содержимым слота автосохранений, чтобы прогресс не потерялся.</summary>
    private void MigrateLegacySave()
    {
        string legacyPath = Path.Combine(Application.persistentDataPath, LegacySaveFileName);
        string targetPath = GetSlotPath(AutosaveSlotId);
        if (!File.Exists(legacyPath) || File.Exists(targetPath)) return;

        try
        {
            File.Copy(legacyPath, targetPath);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Не удалось перенести старое сохранение: {e.Message}");
        }
    }
}

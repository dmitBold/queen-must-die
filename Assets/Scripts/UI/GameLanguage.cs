using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Keep the original text on TMP components so switching back never requires
// reversing an English translation or changing a shared ScriptableObject.
public static class GameLanguage
{
    const string Preference = "QMD.Language";
    public static bool English { get; private set; }
    public static event Action Changed;

    [Serializable] class Entry
    {
        public string ru = "";
        public string en = "";
        public string source = ""; // Optional alias for assets authored in English.
    }
    [Serializable] class Catalogue { public Entry[] entries = Array.Empty<Entry>(); }

    static readonly Dictionary<string, string> translations = new();
    static readonly Dictionary<string, string> originalEnglish = new();
    static readonly Localizer processor = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Initialize()
    {
        English = PlayerPrefs.GetString(Preference,
            Application.systemLanguage == SystemLanguage.Russian ? "ru" : "en") == "en";
        translations.Clear();
        originalEnglish.Clear();
        var asset = Resources.Load<TextAsset>("GameEnglish");
        foreach (var entry in JsonUtility.FromJson<Catalogue>(asset.text).entries)
        {
            translations.Add(entry.ru, entry.en);
            if (!string.IsNullOrEmpty(entry.source))
                originalEnglish.Add(entry.source, entry.ru);
        }
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Zenject can move the shared HUD to DontDestroyOnLoad during Awake.
        if (mode == LoadSceneMode.Single)
        {
            foreach (var label in Object.FindObjectsByType<TMP_Text>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                Bind(label);
            return;
        }
        foreach (var root in scene.GetRootGameObjects())
            Bind(root);
    }

    public static void Bind(GameObject root)
    {
        foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
            Bind(label);
    }

    public static void Bind(TMP_Text label)
    {
        if (label == null || label.textPreprocessor != null) return;
        label.textPreprocessor = processor;
        label.havePropertiesChanged = true;
        label.SetAllDirty();
    }

    public static void Select(int index)
    {
        English = index == 1;
        PlayerPrefs.SetString(Preference, English ? "en" : "ru");
        PlayerPrefs.Save();
        Changed?.Invoke();
        foreach (var label in Object.FindObjectsByType<TMP_Text>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (label.textPreprocessor != processor) continue;
            label.havePropertiesChanged = true;
            label.SetAllDirty();
        }
    }

    public static string Translate(string source)
    {
        if (string.IsNullOrEmpty(source)) return source;
        var key = source.Trim().Replace("\r\n", "\n");
        if (originalEnglish.TryGetValue(key, out var russian)) key = russian;
        else if (!English) return source;
        if (translations.TryGetValue(key, out var result)) return English ? result : key;

        // Interaction prompt, completed quest and item details are composed by the UI.
        if (key.EndsWith(" (E)", StringComparison.Ordinal))
            return Translate(key[..^4]) + " (E)";
        if (key.StartsWith("<s>", StringComparison.Ordinal) && key.EndsWith("</s>", StringComparison.Ordinal))
            return "<s>" + Translate(key[3..^4]) + "</s>";
        int split = key.IndexOf("</b>\n", StringComparison.Ordinal);
        if (split >= 3 && key.StartsWith("<b>", StringComparison.Ordinal))
            return "<b>" + Translate(key[3..split]) + "</b>\n" + Translate(key[(split + 5)..]);
        return source;
    }

    sealed class Localizer : ITextPreprocessor
    {
        public string PreprocessText(string text) => Translate(text);
    }
}

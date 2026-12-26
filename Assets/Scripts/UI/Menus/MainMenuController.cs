using NightCycle;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] private Button newGame;
    [SerializeField] private Button continueGame;
    [SerializeField] private LevelLoader firstLevel;

    [Inject] private SaveManager _saves;
    [Inject] private SettingsMenu _settings;

    private Button _english;
    private Button _russian;

    private void Start()
    {
        newGame.onClick.AddListener(ChooseLanguage);
        continueGame.gameObject.SetActive(_saves.CanContinue);
        continueGame.onClick.AddListener(ContinueGame);
    }

    private void ContinueGame()
    {
        if (_saves.LoadGame())
        {
            newGame.interactable = false;
            continueGame.interactable = false;
        }
        else
            continueGame.gameObject.SetActive(_saves.CanContinue);
    }

    private void ChooseLanguage()
    {
        newGame.gameObject.SetActive(false);
        continueGame.gameObject.SetActive(false);
        _english = LanguageButton("English", -235, 1);
        _russian = LanguageButton("Русский", 235, 0);
    }

    private Button LanguageButton(string title, float x, int language)
    {
        var button = Instantiate(newGame, newGame.transform.parent);
        button.name = title;
        ((RectTransform)button.transform).anchoredPosition = new Vector2(x, 0);
        button.GetComponentInChildren<TMP_Text>(true).text = title;
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            _english.gameObject.SetActive(false);
            _russian.gameObject.SetActive(false);
            GameLanguage.Select(language);
            _settings.OpenInitialBrightness(firstLevel.LoadNext);
        });
        button.gameObject.SetActive(true);
        return button;
    }
}

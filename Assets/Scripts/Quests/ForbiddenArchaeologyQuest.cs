using Cards;
using Core;
using UnityEngine;
using Zenject;

/// <summary>
/// Квест «Запретная археология» в King block Day. Выдаётся после разговора с Ромом (GiveQuest из onDialogueCompleted).
/// Второй этап наступает после любого решения по ExcavationCard2: оба выбора ставят флаг, и компонент переносит его
/// в общий WorldState, поэтому если решение принято до разговора с Ромом, квест выдаётся сразу со второго этапа.
/// Третий этап наступает при прочтении любого из писем в пещерах Cave Day 1 (OnLetterRead): там стоит свой экземпляр
/// компонента без доков; он же переводит квест на этап отчёта при подборе пальца (OnFingerPicked) и ставит флаг знания о смерти Филадельфа (MarkPhiladelphusDead). Этапы только растут.
/// В DayCycle третий экземпляр слушает CardManager дня и завершает квест, когда карта Рома ставит флаг отчёта.
/// </summary>
public class ForbiddenArchaeologyQuest : MonoBehaviour
{
    private const int FindCavesStage = 1;
    private const int ReportStage = 3;

    /// <summary>Ассет квеста «Запретная археология».</summary>
    [SerializeField] private Quest _quest;

    /// <summary>
    /// CardManager, чьи решения слушает компонент: доков в King block Day (ExcavationCard2) или дня в DayCycle
    /// (карта Рома). Пуст в Cave Day 1, где компонент только принимает письма и труп.
    /// </summary>
    [SerializeField] private CardManager _cardManager;

    /// <summary>
    /// StateManager, в который пишет CardManager доков (его поле World State Manual). В King block Day доки
    /// намеренно работают с локальным состоянием сцены, а не с общим WorldState. Нужен только в King block Day: в DayCycle
    /// CardManager дня пишет в общий WorldState, и поле пустое.
    /// </summary>
    [SerializeField] private WorldState _docsWorldState;

    /// <summary>Флаг, который ставят оба выбора ExcavationCard2 (поле Add Flags). Должен совпадать с картой.</summary>
    [SerializeField] private string _excavationDecidedFlag = "quest:forbidden_archaeology:caves";

    /// <summary>Флаг в общем WorldState: квест взят. По нему в День 1 приходит Ром (RequiredFlags его карты).</summary>
    [SerializeField] private string _questTakenFlag = "quest:forbidden_archaeology:taken";

    /// <summary>
    /// Флаг в общем WorldState: Бет знает о смерти Филадельфа (осмотрела труп или прочла его письмо).
    /// Открывает ответ «Он мёртв» в карте Рома.
    /// </summary>
    [SerializeField] private string _philadelphusDeadFlag = "quest:forbidden_archaeology:philadelphus_dead";

    /// <summary>Флаг, который ставят итоговые выборы карты Рома в День 1. По нему квест завершается.</summary>
    [SerializeField] private string _reportedFlag = "quest:forbidden_archaeology:reported";

    private QuestManager _quests;
    private WorldState _worldState;

    [Inject]
    public void Construct(QuestManager questManager, WorldState worldState)
    {
        _quests = questManager;
        _worldState = worldState;
    }

    private void OnEnable()
    {
        if (_cardManager == null) return;

        _cardManager.OnAnyChoiceResolved += OnChoiceResolved;
    }

    private void OnDisable()
    {
        if (_cardManager != null) _cardManager.OnAnyChoiceResolved -= OnChoiceResolved;
    }

    /// <summary>Выдаёт квест; вызывается из onDialogueCompleted Рома.</summary>
    public void GiveQuest()
    {
        if (_quests == null || _quest == null || _quests.HasQuest(_quest)) return;

        _quests.AddQuest(_quest, IsExcavationDecided() ? FindCavesStage : 0);
        _worldState?.AddFlag(_questTakenFlag);
    }

    /// <summary>
    /// Переводит квест с этапа «Найдите путь в пещеры» на следующий; вызывается из noteEvent писем в пещерах.
    /// На других этапах ничего не делает, поэтому второе и повторное прочтение безопасны.
    /// </summary>
    public void OnLetterRead()
    {
        if (_quests == null || _quest == null) return;

        QuestProgress progress = _quests.GetActiveQuests().Find(q => q.Quest == _quest);
        if (progress == null || progress.IsCompleted || progress.CurrentStageIndex != FindCavesStage) return;

        _quests.AdvanceQuest(_quest);
    }

    /// <summary>
    /// Переводит квест на этап «Сообщите Рому…»; вызывается при подборе указательного пальца в Cave Day 1.
    /// Если палец взят раньше письма, пропущенные этапы засчитываются по очереди. На этапе отчёта и позже ничего не делает.
    /// </summary>
    public void OnFingerPicked()
    {
        if (_quests == null || _quest == null) return;

        QuestProgress progress = _quests.GetActiveQuests().Find(q => q.Quest == _quest);
        while (progress != null && !progress.IsCompleted && progress.CurrentStageIndex < ReportStage)
        {
            _quests.AdvanceQuest(_quest);
        }
    }

    /// <summary>
    /// Отмечает, что Бет знает о смерти Филадельфа; вызывается из событий трупа и его письма в Cave Day 1.
    /// </summary>
    public void MarkPhiladelphusDead()
    {
        _worldState?.AddFlag(_philadelphusDeadFlag);
    }

    private void OnChoiceResolved()
    {
        CompleteIfReported();

        // Локальное состояние доков не сохраняется, поэтому решение переносится в общий WorldState:
        // по нему квест выдаётся сразу со второго этапа, в том числе после загрузки.
        if (_docsWorldState != null && _worldState != null && _docsWorldState.HasFlag(_excavationDecidedFlag))
        {
            _worldState.AddFlag(_excavationDecidedFlag);
        }

        if (_quests == null || _quest == null || !IsExcavationDecided()) return;

        QuestProgress progress = _quests.GetActiveQuests().Find(q => q.Quest == _quest);
        if (progress == null || progress.IsCompleted || progress.CurrentStageIndex >= FindCavesStage) return;

        _quests.AdvanceQuest(_quest);
    }

    // Рому можно отчитаться с любого этапа (например, не открыв комнату), поэтому квест завершается сразу.
    private void CompleteIfReported()
    {
        if (_quests == null || _quest == null || _worldState == null || !_worldState.HasFlag(_reportedFlag)) return;

        _quests.CompleteQuest(_quest);
    }

    private bool IsExcavationDecided()
    {
        return _worldState != null && _worldState.HasFlag(_excavationDecidedFlag);
    }
}

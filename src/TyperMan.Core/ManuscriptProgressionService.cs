namespace TyperMan.Core;

public sealed class ManuscriptProgressionService(GameplayState state, Func<DateTimeOffset>? clock = null)
{
    public GameplayState State { get; } = state;
    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);
    public event Action? Changed;
    public event Action? Milestone;
    public event Action? GoalCompleted;
    public Manuscript Create(string title, BookGenre genre)
    {
        if (State.Active is not null) throw new InvalidOperationException("A manuscript is already in progress.");
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Please enter a book title.");
        if (!Enum.IsDefined(genre)) throw new ArgumentException("Please select a genre.");
        var manuscript = new Manuscript { Title = title.Trim(), BookGenre = genre, Genre = GameplayConfig.DisplayName(genre),
            TargetWordCount = GameplayConfig.Target(genre), WritingGoalSize = GameplayConfig.WritingGoalSize,
            CreatedAt = _clock(), Status = ManuscriptStatus.WorkInProgress };
        State.Manuscripts.Add(manuscript); State.ActiveManuscriptId = manuscript.Id;
        State.CurrentUnassignedWordCount = 0; State.HasCompletedFirstLaunch = true; State.PendingNewManuscriptPrompt = false;
        Changed?.Invoke(); Milestone?.Invoke(); return manuscript;
    }
    public void CountWord()
    {
        var manuscript = State.Active;
        if (manuscript is null)
        {
            State.LifetimeWordCount++;
            State.CurrentUnassignedWordCount++; State.LifetimeUnassignedWordCount++; Changed?.Invoke(); return;
        }
        AddPendingWords(manuscript, 1);
        if (manuscript.CurrentGoalWordCount < manuscript.CurrentGoalTarget) { manuscript.NotifyProgress(); Changed?.Invoke(); return; }
        manuscript.CompletedGoalWordCount += manuscript.CurrentGoalTarget;
        manuscript.CurrentGoalWordCount = 0; manuscript.CompletedGoalCount++; State.LifetimeCompletedGoalCount++;
        if (manuscript.CompletedGoalWordCount >= manuscript.TargetWordCount)
        {
            FinishManuscript(manuscript);
        }
        manuscript.NotifyProgress(); Changed?.Invoke(); Milestone?.Invoke(); GoalCompleted?.Invoke();
    }
    private void AddPendingWords(Manuscript manuscript, int count)
    {
        manuscript.CurrentGoalWordCount += count;
        State.LifetimeWordCount += count;
    }
    private void FinishManuscript(Manuscript manuscript)
    {
        manuscript.CompletedAt=manuscript.SentToEditorAt=_clock();
        manuscript.EditorialResponseAt=manuscript.SentToEditorAt+EditorialConfig.ResponseDelay;
        manuscript.Status=ManuscriptStatus.AwaitingEditor;
        State.ActiveManuscriptId=null;State.LifetimeCompletedManuscriptCount++;
        State.CurrentUnassignedWordCount=0;State.PendingNewManuscriptPrompt=true;
    }

    #region Temporary developer progress testing
    public Manuscript? CompleteActiveManuscript()
    {
        var manuscript=State.Active;
        if(manuscript is null)return null;
        int remaining=Math.Max(0,manuscript.TargetWordCount-manuscript.EffectiveWordCount);
        long outstanding=(long)manuscript.TargetWordCount-manuscript.CompletedGoalWordCount;
        int goals=checked((int)((outstanding+manuscript.WritingGoalSize-1)/manuscript.WritingGoalSize));
        State.LifetimeWordCount+=remaining;
        manuscript.CompletedGoalWordCount=manuscript.TargetWordCount;manuscript.CurrentGoalWordCount=0;
        manuscript.CompletedGoalCount+=goals;State.LifetimeCompletedGoalCount+=goals;
        FinishManuscript(manuscript);
        manuscript.NotifyProgress();Changed?.Invoke();Milestone?.Invoke();GoalCompleted?.Invoke();
        return manuscript;
    }
    // Shares normal word accounting, but can never cross a goal boundary.
    public int AdvanceCurrentGoalTo(int target)
    {
        var manuscript = State.Active;
        if (manuscript is null || manuscript.CurrentGoalTarget <= 0) return 0;
        target = Math.Clamp(target, 0, manuscript.CurrentGoalTarget - 1);
        int difference = Math.Max(0, target - manuscript.CurrentGoalWordCount);
        if (difference == 0) return 0;
        AddPendingWords(manuscript, difference);
        manuscript.NotifyProgress(); Changed?.Invoke();
        return difference;
    }
    #endregion
}

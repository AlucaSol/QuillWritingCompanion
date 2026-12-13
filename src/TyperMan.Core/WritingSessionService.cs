namespace TyperMan.Core;

public sealed class WritingSessionService(WritingProgress progress, int goal, Func<DateTimeOffset>? clock = null)
{
    public int Goal { get; } = Math.Max(1, goal);
    public WritingProgress Progress { get; } = progress;
    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.Now);
    public event Action? Changed;
    public event Action? SessionCompleted;

    public void CountWord()
    {
        if (Progress.CurrentSessionWordCount >= Goal) Progress.CurrentSessionWordCount = 0;
        Progress.CurrentSessionWordCount++;
        if (Progress.LifetimeWordCount < long.MaxValue) Progress.LifetimeWordCount++;
        if (Progress.CurrentSessionWordCount == Goal)
        {
            if (Progress.CompletedSessionCount < long.MaxValue) Progress.CompletedSessionCount++;
            Progress.LastSessionCompletionDate = _clock();
            SessionCompleted?.Invoke();
        }
        Changed?.Invoke();
    }
}

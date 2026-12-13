using System.Text.Json.Serialization;

namespace TyperMan.Core;

public sealed class AppSettings
{
    public bool AlwaysOnTop { get; set; } = true;
    public bool IsPinned { get; set; }
    // Physical screen pixels: unambiguous across monitors with different DPI.
    public int? WindowLeft { get; set; }
    public int? WindowTop { get; set; }
    public int SessionWordGoal { get; set; } = GameplayConfig.WritingGoalSize;
    public bool HasAcceptedTrackingNotice { get; set; }
    public bool TrackingEnabled { get; set; }
}

public sealed class WritingProgress
{
    public int CurrentSessionWordCount { get; set; }
    public long LifetimeWordCount { get; set; }
    public long CompletedSessionCount { get; set; }
    public DateTimeOffset? LastSessionCompletionDate { get; set; }
}

public enum ManuscriptStatus { WorkInProgress, Completed, Published, AwaitingEditor, Accepted }
public enum CharacterState { Idle, Typing, SpeedTyping, Sleeping, SleepingTyping, Resting, Celebration }
public enum InputCategory { WritingInput, Space, Backspace, Delete, IgnoredInput }

public sealed class Manuscript : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    public void NotifyProgress() => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(ProgressLabel)));
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Untitled";
    public string Genre { get; set; } = "Fiction";
    private ManuscriptStatus _status;
    public ManuscriptStatus Status { get => _status; set { if(_status==value)return; _status=value; PropertyChanged?.Invoke(this,new(nameof(Status))); } }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    private DateTimeOffset? _publishedAt;
    public DateTimeOffset? PublishedAt { get => _publishedAt; set { if(_publishedAt==value)return; _publishedAt=value; PropertyChanged?.Invoke(this,new(nameof(PublishedAt))); PropertyChanged?.Invoke(this,new(nameof(PublicationLabel))); } }
    public long PublicationSequenceNumber { get; set; }
    public string? BookArtworkId { get; set; }
    [JsonIgnore] public string PublishedWordCountLabel => $"{EffectiveWordCount:N0} words";
    public bool IsDemo { get; set; }
    public BookGenre BookGenre { get; set; }
    public DateTimeOffset? SentToEditorAt { get; set; }
    public DateTimeOffset? EditorialResponseAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public int TargetWordCount { get; set; }
    public int WritingGoalSize { get; set; }
    public int CompletedGoalWordCount { get; set; }
    public int CompletedGoalCount { get; set; }
    public int CurrentGoalWordCount { get; set; }
    [JsonIgnore] public int EffectiveWordCount => CompletedGoalWordCount + CurrentGoalWordCount;
    [JsonIgnore] public int CurrentGoalTarget => Math.Min(WritingGoalSize, Math.Max(0, TargetWordCount - CompletedGoalWordCount));
    [JsonIgnore] public string ProgressLabel => $"{EffectiveWordCount:N0} / {TargetWordCount:N0} words";
    [JsonIgnore] public string TooltipTitle => IsDemo ? $"{Title} · Demo" : Title;
    [JsonIgnore] public string PublicationLabel => PublishedAt is { } date ? $"Published: {date:d MMMM yyyy}" : "Publication: Not recorded";
    [JsonIgnore] public string CompletionLabel => Status == ManuscriptStatus.WorkInProgress
        ? "Completion: In progress"
        : CompletedAt is { } date ? $"Completed: {date:d MMMM yyyy}" : "Completion: Not recorded";

    public static List<Manuscript> CreateDemos(DateTimeOffset now) =>
    [
        new() { Title = "Notes from the Moss", Genre = "Nature writing", Status = ManuscriptStatus.WorkInProgress, CreatedAt = now, IsDemo = true },
        new() { Title = "The Woodland Chronicles", Genre = "Fantasy", Status = ManuscriptStatus.Completed, CreatedAt = now, CompletedAt = now, IsDemo = true },
        new() { Title = "A Small, Quiet World", Genre = "Poetry", Status = ManuscriptStatus.Published, CreatedAt = now, CompletedAt = now, PublishedAt = now, IsDemo = true }
    ];
}

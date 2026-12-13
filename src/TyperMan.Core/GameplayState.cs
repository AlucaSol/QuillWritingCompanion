using System.Text.Json.Serialization;

namespace TyperMan.Core;

// Manuscripts and their statistics are committed as ONE atomic document.
public sealed class GameplayState
{
    public int SchemaVersion { get; set; } = 2;
    public List<Manuscript> Manuscripts { get; set; } = [];
    public Guid? ActiveManuscriptId { get; set; }
    public long LifetimeWordCount { get; set; }
    public long LifetimeLettersReceived { get; set; }
    // Receipt identities are lifetime bookkeeping, never an inbox or unread count.
    // Retain these even when a future inbox removes/archives its letter content.
    public HashSet<Guid> ReceivedLetterIds { get; set; } = [];
    public DateTimeOffset? NextFanMailAt {get;set;}
    public bool FanMailBlocked {get;set;}
    public Dictionary<string,string> LastLetterParagraphs {get;set;}=[];
    public List<Letter> Inbox { get; set; } = [];
    public long LifetimeCompletedGoalCount { get; set; }
    public long LifetimeCompletedManuscriptCount { get; set; }
    public long CurrentUnassignedWordCount { get; set; }
    public long LifetimeUnassignedWordCount { get; set; }
    public bool HasCompletedFirstLaunch { get; set; }
    public DateTimeOffset? LastSeenUtc {get;set;}
    public DateTimeOffset? FirstOpenedAt { get; set; }
    public bool PendingNewManuscriptPrompt { get; set; }
    [JsonIgnore] public Manuscript? Active => Manuscripts.FirstOrDefault(m => m.Id == ActiveManuscriptId && m.Status == ManuscriptStatus.WorkInProgress);
    [JsonIgnore] public GameplayMode Mode => Active is null ? GameplayMode.UnassignedWriting : GameplayMode.ActiveManuscript;
    public void Normalize()
    {
        LifetimeWordCount = Math.Max(0, LifetimeWordCount);
        ReceivedLetterIds ??= [];
        Inbox ??= []; LastLetterParagraphs ??= [];
        ReceivedLetterIds.Remove(Guid.Empty);
        LifetimeLettersReceived = Math.Max(Math.Max(0, LifetimeLettersReceived), ReceivedLetterIds.Count);
        LifetimeCompletedGoalCount = Math.Max(0, LifetimeCompletedGoalCount);
        LifetimeCompletedManuscriptCount = Math.Max(0, LifetimeCompletedManuscriptCount);
        CurrentUnassignedWordCount = Math.Max(0, CurrentUnassignedWordCount);
        LifetimeUnassignedWordCount = Math.Max(0, LifetimeUnassignedWordCount);
        foreach (var m in Manuscripts)
        {
            if (m.TargetWordCount <= 0) m.TargetWordCount = GameplayConfig.Target(m.BookGenre);
            if (m.WritingGoalSize <= 0) m.WritingGoalSize = GameplayConfig.WritingGoalSize;
            m.CompletedGoalWordCount = Math.Clamp(m.CompletedGoalWordCount, 0, m.TargetWordCount);
            m.CompletedGoalCount = Math.Max(0, m.CompletedGoalCount);
            m.CurrentGoalWordCount = Math.Clamp(m.CurrentGoalWordCount, 0, Math.Max(0, m.CurrentGoalTarget - 1));
        }
        if (Active is null) ActiveManuscriptId = null;
        PublicationCatalog.EnsureSequences(Manuscripts);
    }

    public static GameplayState Migrate(WritingProgress old, List<Manuscript> library) => new()
    {
        LifetimeWordCount = Math.Max(0, old.LifetimeWordCount),
        LifetimeCompletedGoalCount = Math.Max(0, old.CompletedSessionCount),
        CurrentUnassignedWordCount = Math.Max(0, old.CurrentSessionWordCount),
        LifetimeUnassignedWordCount = Math.Max(0, old.LifetimeWordCount),
        Manuscripts = library.Where(m => m is not null && !m.IsDemo).ToList()
    };
}

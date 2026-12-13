namespace TyperMan.Core;

public static class SpeechConfig
{
    public static TimeSpan Cooldown { get; } = TimeSpan.FromSeconds(5);
    public static TimeSpan VisibleDuration { get; } = TimeSpan.FromSeconds(4);
    public static TimeSpan FadeDuration { get; } = TimeSpan.FromMilliseconds(300);
    public static TimeSpan WelcomeDelay { get; } = TimeSpan.FromSeconds(1.5);
    public static readonly (double Days, string Category)[] WelcomeThresholds =
        [(180,"SixMonths"),(30,"OneMonth"),(7,"OneWeek"),(3,"ThreeDays"),(1,"OneDay")];
}
public sealed class DialogueCatalogue
{
    public Dictionary<string,string[]> Collections { get; set; } = [];
}

// Dialogue decisions only: no animation state transitions, gameplay writes or background timers.
public sealed class SpeechBubbleService
{
    private readonly DialogueCatalogue _catalogue;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<int,int> _choose;
    private readonly Dictionary<string,string> _last = [];
    private DateTimeOffset _nextResponse, _activeUntil;
    private DateTimeOffset? _availableSince;
    public string? PendingWelcome { get; private set; }
    public string? Text { get; private set; }
    public bool IsActive => Text is not null && _clock() < _activeUntil;
    public event Action? Changed;
    public SpeechBubbleService(DialogueCatalogue catalogue,DateTimeOffset? previousLastSeen,
        Func<DateTimeOffset>? clock=null,Func<int,int>? choose=null)
    {
        _catalogue=catalogue;_clock=clock??(()=>DateTimeOffset.UtcNow);_choose=choose??Random.Shared.Next;
        PendingWelcome=WelcomeCategory(previousLastSeen,_clock());
        if(PendingWelcome is not null && (!_catalogue.Collections.TryGetValue("WelcomeBack/"+PendingWelcome,out var welcome) || welcome.Length==0))
            PendingWelcome=null;
    }
    public static string? WelcomeCategory(DateTimeOffset? previous,DateTimeOffset now)
        => previous is null ? null : SpeechConfig.WelcomeThresholds.FirstOrDefault(t=>(now-previous.Value).TotalDays>=t.Days).Category;
    public void SetAvailable(bool available)
    {
        if(available){_availableSince??=_clock();return;}
        _availableSince=null;Dismiss();
    }
    public TimeSpan? WelcomeWait => PendingWelcome is null || _availableSince is null ? null :
        TimeSpan.FromTicks(Math.Max(1,Math.Max((_availableSince.Value+SpeechConfig.WelcomeDelay).Ticks,Math.Max(_activeUntil.Ticks,_nextResponse.Ticks))-_clock().Ticks));
    public bool TryWelcome()
    {
        if(PendingWelcome is null || _availableSince is null || _clock()<_availableSince+SpeechConfig.WelcomeDelay)return false;
        if(!Show("WelcomeBack/"+PendingWelcome))return false;
        PendingWelcome=null;return true;
    }
    public bool TryThought(CharacterState state,bool pinned=false) => !pinned && Show("Thoughts/"+state);
    public bool TestWelcome()
    {
        var choices=SpeechConfig.WelcomeThresholds.Select(t=>t.Category).Where(c=>_catalogue.Collections.ContainsKey("WelcomeBack/"+c)).ToArray();
        if(choices.Length==0 || !Show("WelcomeBack/"+choices[_choose(choices.Length)]))return false;
        PendingWelcome=null;return true;
    }
    private bool Show(string collection)
    {
        var now=_clock();if(_availableSince is null || now<_nextResponse || IsActive)return false;
        if(!_catalogue.Collections.TryGetValue(collection,out var lines) || lines.Length==0)return false;
        var options=lines.Length>1?lines.Where(l=>l!=_last.GetValueOrDefault(collection)).ToArray():lines;
        if(options.Length==0)options=lines;
        Text=options[_choose(options.Length)];_last[collection]=Text;
        _nextResponse=now+SpeechConfig.Cooldown;_activeUntil=now+SpeechConfig.VisibleDuration+SpeechConfig.FadeDuration;
        Changed?.Invoke();return true;
    }
    public void Dismiss(){if(Text is null)return;Text=null;_activeUntil=DateTimeOffset.MinValue;Changed?.Invoke();}
}

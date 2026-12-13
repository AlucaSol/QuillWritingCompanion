using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using TyperMan.Core;
using TyperMan.Services;
namespace TyperMan.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly PersistenceService _store;
    private readonly Func<DateTimeOffset> _clock;
    public SpeechBubbleService Speech {get;}
    public bool CanSpeak => IsHome && !_dialogOpen && !_resetting && Game.HasCompletedFirstLaunch && Settings.HasAcceptedTrackingNotice;
    private readonly DispatcherTimer _saveTimer;
    private readonly WordCountingService _words = new();
    private KeyboardActivityService? _keyboard;
    private bool _dirty, _resetting, _dialogOpen;
    private enum Scene { Home, Library, Achievements, Letters, PatchNotes }
    private Scene _scene;
    private string _status = "";
    private (Guid?, int) _libraryVersion;
    private readonly HashSet<Manuscript> _observedManuscripts=[];
    public AppSettings Settings { get; }
    public GameplayState Game { get; }
    public ManuscriptProgressionService Progression { get; }
    public PublicationService Publication { get; }
    public LetterReceiptService Letters { get; }
    public EditorialService Editorial { get; }
    private EditorialScheduler? _editorialScheduler;
    public CharacterStateController Character { get; } = new();
    public IEnumerable<Manuscript> Library => Game.Manuscripts.Where(m => !m.IsDemo && m.Status is not (ManuscriptStatus.AwaitingEditor or ManuscriptStatus.Accepted));
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? WindowSettingsChanged, ConsentRequested, MenuCloseRequested, NewBookRequested, ResetRequested;
    public event Action? CelebrationRequested;
    public MainViewModel(PersistenceService store,Func<DateTimeOffset>? clock=null)
    {
        _store = store;_clock=clock??(()=>DateTimeOffset.UtcNow);
        Settings = store.Load("settings.json", () => new AppSettings());
        Settings.SessionWordGoal = GameplayConfig.WritingGoalSize;
        Settings.TrackingEnabled &= Settings.HasAcceptedTrackingNotice;
        Game = store.Load("gameplay.json", () => GameplayState.Migrate(
            store.Load("progress.json", () => new WritingProgress()),
            store.Load("library.json", () => new List<Manuscript>())));
        Game.Manuscripts ??= [];
        Game.Manuscripts.RemoveAll(m => m is null || m.IsDemo);
        Game.Normalize();
        Speech=new SpeechBubbleService(DialogueResources.Catalogue,Game.LastSeenUtc,_clock);
        Game.LastSeenUtc??=_clock();
        bool initialiseStartDate=Game.FirstOpenedAt is null;
        Game.FirstOpenedAt ??= DateTimeOffset.Now;
        _libraryVersion = (Game.ActiveManuscriptId, Game.Manuscripts.Count);
        if (Game.Active is not null) Game.HasCompletedFirstLaunch = true;
        _status = store.LastError ?? "";
        _saveTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(15) };
        _saveTimer.Tick += SaveTick;
        Letters = new LetterReceiptService(Game);
        Letters.Received += () => { OnPropertyChanged(nameof(LifetimeLettersText)); MarkDirty(); Flush(); };
        Progression = new ManuscriptProgressionService(Game);
        Publication = new PublicationService(Game,()=>LibraryResourceService.Shared.Assets.Books.Select(b=>b.ArtworkId).ToArray(),
            ()=> { NotifyProgress(); OnPropertyChanged(nameof(Library)); MarkDirty(); Flush(); });
        Editorial = new EditorialService(Game,Letters,m=>Publication.Publish(m,false),()=>
        { OnPropertyChanged(nameof(LifetimeLettersText));OnPropertyChanged(nameof(PublishedBooks));OnPropertyChanged(nameof(Library));MarkDirty();Flush(); },clock:_clock,content:LetterResources.Content());
        Editorial.Changed+=()=>{(ReceiveUnusualCommand as RelayCommand)?.RaiseCanExecuteChanged();(ReceiveFanCommand as RelayCommand)?.RaiseCanExecuteChanged();(AccelerateFanCommand as RelayCommand)?.RaiseCanExecuteChanged();OnPropertyChanged(nameof(Inbox));OnPropertyChanged(nameof(HasUnreadLetters));(AccelerateEditorCommand as RelayCommand)?.RaiseCanExecuteChanged();};
        _words.WordCounted += Progression.CountWord;
        _words.WordCounted += Character.WordCompleted;
        _words.TypingActivity += Character.Type;
        Character.Changed += () => OnPropertyChanged(nameof(CharacterState));
        Progression.Changed += () => { NotifyProgress(); MarkDirty(); _editorialScheduler?.Schedule(); (AccelerateEditorCommand as RelayCommand)?.RaiseCanExecuteChanged(); };
        Progression.Milestone += () => Flush();
        Progression.GoalCompleted += () => { if (Character.Celebrate()) CelebrationRequested?.Invoke(); };
        ToggleLibraryCommand = Command(() => IsLibrary = !IsLibrary);
        HomeCommand = Command(() => SetScene(Scene.Home));
        ToggleTrackingCommand = Command(ToggleTracking);
        AchievementsCommand = Command(() => IsAchievements = !IsAchievements);
        LettersCommand = Command(() => { Editorial.Check(); IsLetters = !IsLetters; });
        NewBookCommand = Command(RequestNewBook);
        WipeCommand = Command(() => ResetRequested?.Invoke());
        PatchNotesCommand = Command(() => IsPatchNotes = !IsPatchNotes);
        ExitCommand = Command(() => Application.Current.Shutdown());
        InitializeDeveloperCommands();
        ObserveManuscripts();
        // Persist additive sequence migration through the existing save system.
        if(Game.Manuscripts.Any(m=>m.Status==ManuscriptStatus.Published)) MarkDirty();
        Publication.AssignMissingArtwork();
        if(initialiseStartDate) { MarkDirty(); Flush(); }
        _editorialScheduler=new EditorialScheduler(Editorial);
    }
    private ICommand Command(Action action, Func<bool>? canExecute = null) =>
        new RelayCommand(() => { MenuCloseRequested?.Invoke(); action(); }, canExecute);
    private void ShowComingSoon(string name) => MessageBox.Show(Application.Current.MainWindow, name + " · Coming soon", "TyperMan");
    public bool AlwaysOnTop
    {
        get => Settings.AlwaysOnTop;
        set { if (value == Settings.AlwaysOnTop) return; Settings.AlwaysOnTop = value; OnPropertyChanged(); WindowSettingsChanged?.Invoke(); MarkDirty(); MenuCloseRequested?.Invoke(); }
    }
    public bool IsPinned
    {
        get => Settings.IsPinned;
        set { if (value == Settings.IsPinned) return; Settings.IsPinned = value; OnPropertyChanged(); WindowSettingsChanged?.Invoke(); MarkDirty(); MenuCloseRequested?.Invoke(); }
    }
    public bool IsLibrary { get => _scene==Scene.Library; set => SetScene(value?Scene.Library:Scene.Home); }
    public bool IsAchievements { get => _scene==Scene.Achievements; set => SetScene(value?Scene.Achievements:Scene.Home); }
    public bool IsLetters { get=>_scene==Scene.Letters; set=>SetScene(value?Scene.Letters:Scene.Home); }
    public bool IsPatchNotes { get=>_scene==Scene.PatchNotes; set=>SetScene(value?Scene.PatchNotes:Scene.Home); }
    public IEnumerable<Letter> Inbox=>Editorial.OrderedInbox;
    public bool HasUnreadLetters=>!_resetting && Game.Inbox.Any(l=>!l.IsRead);
    public bool IsHome => _scene==Scene.Home;
    private void SetScene(Scene scene)
    {
        _scene=scene;
        foreach(var name in new[]{nameof(IsLibrary),nameof(IsAchievements),nameof(IsLetters),nameof(IsPatchNotes),nameof(IsHome),nameof(CanSpeak),nameof(LibraryMenuText),nameof(AchievementsMenuText),nameof(LettersMenuText),nameof(PublishedBooks)}) OnPropertyChanged(name);
    }
    public string LettersMenuText => IsLetters ? "Close Mail" : "Quill's Mail";
    public string AchievementsMenuText => IsAchievements ? "Close Journal" : "Quill's Journal";
    public string DateStartedText => "Date started: " + Game.FirstOpenedAt?.ToString("dd/MM/yyyy",System.Globalization.CultureInfo.InvariantCulture);
    public string LifetimeWordsText => Game.LifetimeWordCount.ToString("N0");
    public string LifetimeLettersText => Game.LifetimeLettersReceived.ToString("N0");
    public IEnumerable<Manuscript> PublishedBooks => Game.Manuscripts.Where(m=>!m.IsDemo && m.Status==ManuscriptStatus.Published)
        .OrderByDescending(m=>m.PublicationSequenceNumber).ThenByDescending(m=>m.PublishedAt).ThenBy(m=>m.Id);
    public bool HasActiveManuscript => Game.Active is not null;
    public CharacterState CharacterState => Character.State;
    public string LibraryMenuText => IsLibrary ? "Close Library" : "Quill's Library";
    public string TrackingMenuText => Settings.TrackingEnabled ? "Pause typing" : "Resume typing";
    public string ProgressText => Game.Active is { } m ? $"{m.CurrentGoalWordCount:N0} / {m.CurrentGoalTarget:N0} words written" : $"{Game.CurrentUnassignedWordCount:N0} words written";
    public int ProgressValue => Game.Active?.CurrentGoalWordCount ?? 0;
    public int Goal => Game.Active?.CurrentGoalTarget ?? GameplayConfig.WritingGoalSize;
    public string Status { get => _status; private set { _status = value; OnPropertyChanged(); } }
    public ICommand ToggleLibraryCommand { get; }
    public ICommand HomeCommand { get; }
    public ICommand ToggleTrackingCommand { get; }
    public ICommand AchievementsCommand { get; }
    public ICommand LettersCommand { get; }
    public ICommand ExitCommand { get; }
    public ICommand NewBookCommand { get; }
    public ICommand WipeCommand { get; }
    public ICommand PatchNotesCommand { get; }
    #region Temporary developer testing
    public ICommand TestSleepingCommand { get; private set; } = null!;
    public ICommand TestRestingCommand { get; private set; } = null!;
    public ICommand TestIdleCommand { get; private set; } = null!;
    public ICommand TestNearGoalCompletionCommand { get; private set; } = null!;
    public ICommand CompleteBookCommand { get; private set; } = null!;
    public ICommand ReceiveUnusualCommand {get;private set;}=null!;
    public ICommand TestThoughtCommand {get;private set;}=null!;
    public ICommand TestWelcomeCommand {get;private set;}=null!;
    public ICommand ReceiveFanCommand {get;private set;}=null!;
    public ICommand AccelerateFanCommand {get;private set;}=null!;
    public ICommand ExpireReadCommand {get;private set;}=null!;
    public ICommand SendToEditorCommand {get;private set;}=null!;
    public ICommand AccelerateEditorCommand {get;private set;}=null!;
    private void InitializeDeveloperCommands()
    {
        TestSleepingCommand = Command(() => Character.TriggerDeveloperState(CharacterState.Sleeping));
        TestRestingCommand = Command(() => Character.TriggerDeveloperState(CharacterState.Resting));
        TestIdleCommand = Command(() => Character.TriggerDeveloperState(CharacterState.Idle));
        TestNearGoalCompletionCommand = Command(PrepareNearGoalCompletion, () => HasActiveManuscript);
        CompleteBookCommand = Command(CompleteBook, () => HasActiveManuscript);
        SendToEditorCommand=Command(()=>{_words.ClearPending();Progression.CompleteActiveManuscript();},()=>HasActiveManuscript);
        ReceiveUnusualCommand=Command(Editorial.ReceiveUnusual,()=>Editorial.CanReceiveUnusual);
        TestThoughtCommand=Command(()=>ShowTestSpeech(()=>Speech.TryThought(CharacterState)));
        TestWelcomeCommand=Command(()=>ShowTestSpeech(()=>Speech.TestWelcome()));
        ReceiveFanCommand=Command(Editorial.ReceiveFan,()=>Editorial.CanReceiveFan);
        AccelerateFanCommand=Command(Editorial.AccelerateFan,()=>Editorial.CanReceiveFan);
        ExpireReadCommand=Command(Editorial.ExpireRead);
        AccelerateEditorCommand=Command(Editorial.Accelerate,()=>Editorial.CanAccelerate);
    }
    private void ShowTestSpeech(Action show)
    {
        SetScene(Scene.Home);
        // Allow the home view's visibility binding to enable its shared presenter first.
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(CanSpeak)show();}));
    }
    private void CompleteBook()
    {
        // Resolve the available embedded artwork before changing gameplay data.
        _ = LibraryResourceService.Shared.Assets;
        _words.ClearPending();
        if(Progression.CompleteActiveManuscript() is { } manuscript) {Publication.Publish(manuscript);Editorial.Check();}
    }
    private void PrepareNearGoalCompletion()
    {
        if (Game.Active is not { } manuscript) return;
        int target = Math.Max(0, manuscript.CurrentGoalTarget - 10);
        if (Progression.AdvanceCurrentGoalTo(target) > 0) Flush();
    }
    #endregion
    public bool HandleCog()
    {
        if (!Game.PendingNewManuscriptPrompt || HasActiveManuscript) return false;
        Game.PendingNewManuscriptPrompt = false; MarkDirty(); Flush(); RequestNewBook(); return true;
    }
    public void RequestNewBook() { if (!HasActiveManuscript) NewBookRequested?.Invoke(); }
    public void CompleteFirstLaunch() { Game.HasCompletedFirstLaunch = true; OnPropertyChanged(nameof(CanSpeak)); Game.PendingNewManuscriptPrompt = false; MarkDirty(); Flush(); }
    public void CreateBook(string title, BookGenre genre) { _words.ClearPending(); Progression.Create(title, genre); IsLibrary = false; }
    public void SetDialogOpen(bool open) { _dialogOpen = open; _words.ClearPending(); OnPropertyChanged(nameof(CanSpeak)); }
    internal void Input(InputCategory category) { if (!_dialogOpen && !_resetting && Settings.TrackingEnabled) _words.Process(category); }
    public void AttachKeyboard(KeyboardActivityService keyboard)
    {
        _keyboard = keyboard; keyboard.Activity += Input;
        if (Settings.HasAcceptedTrackingNotice && Settings.TrackingEnabled) SetTracking(true);
    }
    public void AcceptNotice(bool enable) { Settings.HasAcceptedTrackingNotice = true; SetTracking(enable); }
    private void ToggleTracking()
    {
        if (!Settings.HasAcceptedTrackingNotice) { ConsentRequested?.Invoke(); return; }
        SetTracking(!Settings.TrackingEnabled);
    }
    private void SetTracking(bool enabled)
    {
        _words.ClearPending();
        try
        {
            if (enabled) _keyboard?.Start(); else _keyboard?.Stop();
            Settings.TrackingEnabled = enabled && _keyboard?.IsRunning == true; Status = "";
        }
        catch (System.ComponentModel.Win32Exception) { Settings.TrackingEnabled = false; Status = "Keyboard tracking is unavailable. Tracking is paused."; }
        Character.Track(Settings.TrackingEnabled); OnPropertyChanged(nameof(TrackingMenuText)); MarkDirty();
    }
    public void FactoryReset()
    {
        // All saves are synchronous on this dispatcher; none can be in flight here.
        _resetting = true; Speech.SetAvailable(false);OnPropertyChanged(nameof(CanSpeak));OnPropertyChanged(nameof(Inbox));OnPropertyChanged(nameof(HasUnreadLetters)); _words.ClearPending(); Character.Track(false);
        _saveTimer.Stop(); _dirty = false; _store.DisableSaving();
        Character.Dispose(); Letters.Dispose(); _editorialScheduler?.Dispose(); _keyboard?.Stop(); _store.DeleteApplicationData();
    }
    public void MarkDirty() { if (_resetting) return; _dirty = true; if (!_saveTimer.IsEnabled) _saveTimer.Start(); }
    private void SaveTick(object? sender, EventArgs e) { _saveTimer.Stop(); Flush(); }
    public bool Flush()
    {
        if (_resetting || !_dirty) return true;
        Game.LastSeenUtc=_clock();
        bool saved = _store.Save("gameplay.json", Game);
        saved &= _store.Save("settings.json", Settings);
        _dirty = !saved;
        if (!saved) Status = "Unable to save local data. Check the TyperMan data folder permissions.";
        return saved;
    }
    private void NotifyProgress()
    {
        ObserveManuscripts();
        OnPropertyChanged(nameof(LifetimeWordsText));
        foreach (var name in new[] { nameof(ProgressText), nameof(ProgressValue), nameof(Goal), nameof(HasActiveManuscript) }) OnPropertyChanged(name);
        var version = (Game.ActiveManuscriptId, Game.Manuscripts.Count);
        if (version != _libraryVersion)
        {
            _libraryVersion = version; OnPropertyChanged(nameof(Library));
            if (TestNearGoalCompletionCommand is RelayCommand command) command.RaiseCanExecuteChanged();
            if (CompleteBookCommand is RelayCommand complete) complete.RaiseCanExecuteChanged();
            (SendToEditorCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }
    private void ObserveManuscripts()
    {
        foreach(var manuscript in Game.Manuscripts)
            if(_observedManuscripts.Add(manuscript)) manuscript.PropertyChanged+=ManuscriptChanged;
    }
    private void ManuscriptChanged(object? sender,PropertyChangedEventArgs e)
    {
        if(e.PropertyName is not (nameof(Manuscript.Status) or nameof(Manuscript.PublishedAt)))return;
        PublicationCatalog.EnsureSequences(Game.Manuscripts);
        if(e.PropertyName==nameof(Manuscript.Status)) Publication.AssignMissingArtwork();
        OnPropertyChanged(nameof(Library)); MarkDirty();
        OnPropertyChanged(nameof(PublishedBooks));
        _editorialScheduler?.Schedule();
    }
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public void Dispose()
    {
        _saveTimer.Stop(); _saveTimer.Tick -= SaveTick; Character.Dispose(); Letters.Dispose(); _editorialScheduler?.Dispose();
        foreach(var manuscript in _observedManuscripts) manuscript.PropertyChanged-=ManuscriptChanged;
        _observedManuscripts.Clear();
        if (_keyboard is not null) _keyboard.Activity -= Input;
        _words.ClearPending(); Speech.SetAvailable(false);MarkDirty();_saveTimer.Stop();Flush();
    }
}
public sealed class RelayCommand(Action execute, Func<bool>? canExecute = null) : ICommand
{
    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) { if (CanExecute(parameter)) execute(); }
    public event EventHandler? CanExecuteChanged;
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

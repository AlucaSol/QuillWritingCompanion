using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TyperMan;
using TyperMan.Core;
using TyperMan.Interop;
using TyperMan.Services;
using TyperMan.ViewModels;
using TyperMan.Views;

namespace TyperMan.Tests;

internal static partial class Program
{
    private static int _passed, _failed;
    [STAThread]
    private static int Main(string[] args)
    {
        if(args.Contains("--icon-smoke")) return IconSmoke();
        if(args.Contains("--font-smoke")) return FontSmoke();
        if(args.Contains("--library-preview") || args.Contains("--library-snapshots")) return LibraryPreview(args.Contains("--library-snapshots"));
        Test("writing + space counts one word", () => Equal(1, Count(InputCategory.WritingInput, InputCategory.WritingInput, InputCategory.Space)));
        Test("repeated spaces do not count", () => Equal(1, Count(InputCategory.WritingInput, InputCategory.Space, InputCategory.Space)));
        Test("space alone does not count", () => Equal(0, Count(InputCategory.Space)));
        Test("backspace alone does not count", () => Equal(0, Count(InputCategory.Backspace, InputCategory.Space)));
        Test("delete alone does not count", () => Equal(0, Count(InputCategory.Delete, InputCategory.Space)));
        Test("held key repeats produce one activity event until release", () =>
        {
            var filter = new KeyRepeatFilter();
            Check(filter.Press(0x41));
            Check(!filter.Press(0x41));
            filter.Release(0x41);
            Check(filter.Press(0x41));
            filter.Clear();
            Check(filter.Press(0x41));
        });
        Test("erasing a pending word prevents a count", () => Equal(0, Count(InputCategory.WritingInput, InputCategory.Backspace, InputCategory.Backspace, InputCategory.Space)));
        Test("partial backspace preserves pending word", () => Equal(1, Count(InputCategory.WritingInput, InputCategory.WritingInput, InputCategory.Backspace, InputCategory.Space)));
        Test("delete leaves anonymous pending count intact", () => Equal(1, Count(InputCategory.WritingInput, InputCategory.Delete, InputCategory.Space)));
        Test("ignored input does not count", () => Equal(0, Count(InputCategory.IgnoredInput, InputCategory.Space)));
        Test("clearing pending state prevents a word", () =>
        {
            var words = new WordCountingService(); int total = 0; words.WordCounted += () => total++;
            words.Process(InputCategory.WritingInput); words.ClearPending(); words.Process(InputCategory.Space); Equal(0, total);
        });
        Test("only writing input emits generic activity", () =>
        {
            var words = new WordCountingService(); int activity = 0; words.TypingActivity += () => activity++;
            foreach (InputCategory category in Enum.GetValues<InputCategory>()) words.Process(category);
            Equal(1, activity);
        });
        Test("key releases are ignored for every virtual key", () =>
        {
            for (ushort key = 0; key < 256; key++) Equal(InputCategory.IgnoredInput, KeyboardActivityService.Classify(key, true, false));
        });
        Test("Ctrl Alt and Windows shortcuts are ignored", () =>
        {
            for (ushort key = 0; key < 256; key++) Equal(InputCategory.IgnoredInput, KeyboardActivityService.Classify(key, false, true));
        });
        Test("modifiers navigation media and function keys are ignored", () =>
        {
            ushort[] keys = [0x10, 0x11, 0x12, 0x1B, 0x09, 0x0D, 0x14, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x5B, 0x5C, 0x70, 0x87, 0xAD, 0xB3, 0xFF];
            foreach (var key in keys) Equal(InputCategory.IgnoredInput, KeyboardActivityService.Classify(key, false, false));
        });
        Test("letters numbers punctuation and Shift writing qualify", () =>
        {
            ushort[] keys = [0x41, 0x5A, 0x30, 0x39, 0x60, 0x69, 0xBA, 0xBF, 0xDB, 0xDE, 0xE2];
            foreach (var key in keys) Equal(InputCategory.WritingInput, KeyboardActivityService.Classify(key, false, false));
        });
        Test("space backspace and delete classify distinctly", () =>
        {
            Equal(InputCategory.Space, KeyboardActivityService.Classify(0x20, false, false));
            Equal(InputCategory.Backspace, KeyboardActivityService.Classify(0x08, false, false));
            Equal(InputCategory.Delete, KeyboardActivityService.Classify(0x2E, false, false));
        });
        Test("3000 words complete one session with local completion timestamp", () =>
        {
            var now = DateTimeOffset.Now; var progress = new WritingProgress(); var sessions = new WritingSessionService(progress, 3000, () => now); int events = 0;
            sessions.SessionCompleted += () => events++;
            for (int i = 0; i < 3000; i++) sessions.CountWord();
            Equal(3000, progress.CurrentSessionWordCount); Equal(3000L, progress.LifetimeWordCount);
            Equal(1L, progress.CompletedSessionCount); Equal(1, events); Equal<DateTimeOffset?>(now, progress.LastSessionCompletionDate);
            sessions.CountWord(); Equal(1, progress.CurrentSessionWordCount); Equal(3001L, progress.LifetimeWordCount); Equal(1L, progress.CompletedSessionCount);
        });
        Test("multiple sessions preserve lifetime totals", () =>
        {
            var progress = new WritingProgress(); var sessions = new WritingSessionService(progress, 3);
            for (int i = 0; i < 8; i++) sessions.CountWord();
            Equal(2, progress.CurrentSessionWordCount); Equal(8L, progress.LifetimeWordCount); Equal(2L, progress.CompletedSessionCount);
        });
        Test("restored completed session starts at one without duplicating completion", () =>
        {
            var progress = new WritingProgress { CurrentSessionWordCount = 3000, LifetimeWordCount = 9000, CompletedSessionCount = 3 };
            new WritingSessionService(progress, 3000).CountWord();
            Equal(1, progress.CurrentSessionWordCount); Equal(9001L, progress.LifetimeWordCount); Equal(3L, progress.CompletedSessionCount);
        });
        Test("invalid goal is guarded", () => { var p = new WritingProgress(); new WritingSessionService(p, 0).CountWord(); Equal(1L, p.CompletedSessionCount); });
        Test("aggregate long counters saturate without becoming negative", () =>
        {
            var progress = new WritingProgress { LifetimeWordCount = long.MaxValue, CompletedSessionCount = long.MaxValue };
            new WritingSessionService(progress, 1).CountWord(); Equal(long.MaxValue, progress.LifetimeWordCount); Equal(long.MaxValue, progress.CompletedSessionCount);
        });
        WithTemp(directory =>
        {
            var store = new PersistenceService(directory);
            Test("missing files use privacy-safe defaults", () => { var s = store.Load("settings.json", () => new AppSettings()); Check(s.AlwaysOnTop && !s.IsPinned && !s.TrackingEnabled); });
            Test("settings roundtrip and atomic replacement", () =>
            {
                Check(store.Save("settings.json", new AppSettings { WindowLeft = -1400, IsPinned = true }));
                Check(store.Save("settings.json", new AppSettings { WindowLeft = -1700, IsPinned = false }));
                var loaded = store.Load("settings.json", () => new AppSettings()); Equal<int?>(-1700, loaded.WindowLeft); Check(!loaded.IsPinned); Check(!File.Exists(Path.Combine(directory, "settings.json.tmp")));
            });
            Test("malformed JSON falls back gracefully", () => { File.WriteAllText(Path.Combine(directory, "bad.json"), "{broken"); Equal(5000, store.Load("bad.json", () => new AppSettings()).SessionWordGoal); });
            Test("null JSON falls back gracefully", () => { File.WriteAllText(Path.Combine(directory, "null.json"), "null"); Check(!store.Load("null.json", () => new AppSettings()).TrackingEnabled); });
            Test("progress and completion timestamp roundtrip", () =>
            {
                var now = DateTimeOffset.Now; Check(store.Save("progress.json", new WritingProgress { CurrentSessionWordCount = 42, LifetimeWordCount = 3042, CompletedSessionCount = 1, LastSessionCompletionDate = now }));
                var p = store.Load("progress.json", () => new WritingProgress()); Equal(42, p.CurrentSessionWordCount); Equal(3042L, p.LifetimeWordCount); Equal<DateTimeOffset?>(now, p.LastSessionCompletionDate);
            });
            Test("demo timestamps persist and work in progress has no completion", () =>
            {
                var now = DateTimeOffset.Now; var demos = Manuscript.CreateDemos(now); Check(store.Save("library.json", demos));
                var loaded = store.Load("library.json", () => new List<Manuscript>()); Equal(3, loaded.Count); Check(loaded.All(x => x.IsDemo));
                Equal<DateTimeOffset?>(null, loaded[0].CompletedAt); Equal("Completion: In progress", loaded[0].CompletionLabel);
                Equal<DateTimeOffset?>(now, loaded[1].CompletedAt); Equal<DateTimeOffset?>(now, loaded[2].PublishedAt);
            });
            Test("invalid persisted state is sanitized", () =>
            {
                var settings = new AppSettings { SessionWordGoal = -1, TrackingEnabled = true };
                var p = new WritingProgress { CurrentSessionWordCount = -20, LifetimeWordCount = -2, CompletedSessionCount = -1 };
                var items = new List<Manuscript> { null!, new() { Status = (ManuscriptStatus)99 }, new() { Status = ManuscriptStatus.WorkInProgress, CompletedAt = DateTimeOffset.Now } };
                PersistenceService.Sanitize(settings, p, items);
                Equal(5000, settings.SessionWordGoal); Check(!settings.TrackingEnabled); Equal(0, p.CurrentSessionWordCount); Equal(0L, p.LifetimeWordCount); Equal(0L, p.CompletedSessionCount);
                Equal(1, items.Count); Equal<DateTimeOffset?>(null, items[0].CompletedAt);
            });
            Test("write failure is nonfatal", () => { var blocked = Path.Combine(directory, "file"); File.WriteAllText(blocked, "x"); Check(!new PersistenceService(blocked).Save("settings.json", new AppSettings())); });
            Test("persisted progress contains aggregate fields only", () =>
            {
                using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "progress.json")));
                var names = json.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
                Check(names.SequenceEqual(new[] { "CompletedSessionCount", "CurrentSessionWordCount", "LastSessionCompletionDate", "LifetimeWordCount" }.Order()));
            });
        });
        GameplayTests();
        DeveloperAnimationTests();
        DeveloperProgressTests();
        ArtworkTests();
        CharacterStateMachineTests();
        LibraryTests();
        PublicationTests();
        AchievementsTests();
        EditorialTests();
        CorrespondenceTests();
        PersonalityTests();
        if (args.Contains("--desktop-smoke")) DesktopSmoke();
        Console.WriteLine($"{_passed} passed; {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void DesktopSmoke()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources["HandwritingFont"]=new FontFamily("pack://application:,,,/TyperMan;component/Assets/Fonts/#Handwriting");
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/TyperMan;component/Resources/Styles.xaml", UriKind.Relative) });
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/TyperMan;component/Assets/Character/Placeholder.xaml", UriKind.Relative) });
        LibraryDesktopTests();
        PublicationDesktopTests();
        AchievementsDesktopTests();
        EditorialDesktopTests();
        PersonalityDesktopTests();
        WithTemp(directory =>
        {
            using var model = new MainViewModel(new PersistenceService(directory));
            var main = new MainWindow { DataContext = model }; var cog = new SettingsWindow { DataContext = model };
            using var manager = new WindowManagementService(main, cog, model.Settings, model.MarkDirty);
            model.WindowSettingsChanged += manager.ApplySettings;
            model.MenuCloseRequested += cog.CloseMenu;
            var handle = new WindowInteropHelper(main).Handle;
            using var keyboard = new KeyboardActivityService(HwndSource.FromHwnd(handle));
            model.AttachKeyboard(keyboard);
            Test("no keyboard registration before consent", () => Check(!keyboard.IsRunning));
            var foreground = NativeMethods.GetForegroundWindow();
            manager.RestorePosition(); main.Show(); Pump();
            Test("WPF widget renders at configured size with transparency", () => { Check(main.IsVisible && cog.IsVisible); Check(main.AllowsTransparency); Equal(320d, main.ActualWidth); Equal(280d, main.ActualHeight); });
            Test("ordinary widget show does not activate", () => Equal(foreground, NativeMethods.GetForegroundWindow()));
            Test("pin applies real native click-through only to visual window", () =>
            {
                model.IsPinned = true;
                Check((NativeMethods.GetExtendedStyle(handle) & NativeMethods.WsExTransparent) != 0);
                Check((NativeMethods.GetExtendedStyle(new WindowInteropHelper(cog).Handle) & NativeMethods.WsExTransparent) == 0);
            });
            Test("topmost toggles independently of pin", () => { model.AlwaysOnTop = false; Check(model.IsPinned && !main.Topmost && !cog.Topmost); model.AlwaysOnTop = true; Check(main.Topmost && cog.Topmost); });
            Test("unpin removes native click-through", () => { model.IsPinned = false; Check((NativeMethods.GetExtendedStyle(handle) & NativeMethods.WsExTransparent) == 0); });
            Test("offscreen position is clamped and cog follows", () =>
            {
                NativeMethods.SetWindowPos(handle, 0, -30000, -30000, 0, 0, NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
                manager.ClampToDesktop(); Pump();
                NativeMethods.GetWindowRect(handle, out var rect); var work = NativeMethods.WorkArea(handle);
                Check(rect.Left >= work.Left && rect.Top >= work.Top && rect.Right <= work.Right && rect.Bottom <= work.Bottom);
                NativeMethods.GetWindowRect(new WindowInteropHelper(cog).Handle, out var cogRect);
                double scale = NativeMethods.GetDpiForWindow(handle) / 96d;
                Check(Math.Abs(cogRect.Right - (rect.Right - 8 * scale)) <= 1);
            });
            Test("scene navigation moves as one group and dropdown stays inside widget",()=>
            {
                foreach(var command in new[]{model.HomeCommand,model.ToggleLibraryCommand,model.AchievementsCommand,model.LettersCommand})
                {
                    command.Execute(null);Pump();
                    NativeMethods.GetWindowRect(handle,out var scene);
                    NativeMethods.GetWindowRect(new WindowInteropHelper(cog).Handle,out var navigation);
                    double scale=NativeMethods.GetDpiForWindow(handle)/96d;
                    Check(Math.Abs(navigation.Top-scene.Top-NavigationLayout.Top(model,scene.Height/scale)*scale)<=1);
                    var back=(System.Windows.Controls.Button)cog.FindName("Back");
                    Equal(!model.IsHome,back.IsVisible);
                    var popup=(Popup)cog.FindName("SettingsPopup");popup.IsOpen=true;Pump();
                    NativeMethods.GetWindowRect(((HwndSource)PresentationSource.FromVisual(popup.Child)).Handle,out var menu);
                    Check(menu.Left>=scene.Left && menu.Right<=scene.Right && menu.Top>=scene.Top && menu.Bottom<=scene.Bottom);
                    popup.IsOpen=false;
                    if(!model.IsHome){back.Command.Execute(null);Pump();Check(model.IsHome);}
                }
            });
            Test("library command toggles scene and back returns home", () => { model.ToggleLibraryCommand.Execute(null); Check(model.IsLibrary); model.HomeCommand.Execute(null); Check(!model.IsLibrary); model.ToggleLibraryCommand.Execute(null); model.ToggleLibraryCommand.Execute(null); Check(!model.IsLibrary); });
            Test("settings popup opens while pinned and stays in work area", () =>
            {
                model.IsPinned = true;
                var popup = (Popup)cog.FindName("SettingsPopup"); popup.IsOpen = true; Pump();
                Check(popup.IsOpen);
                var source = (HwndSource)PresentationSource.FromVisual(popup.Child);
                NativeMethods.GetWindowRect(source.Handle, out var rect); var work = NativeMethods.WorkArea(handle);
                Check(rect.Left >= work.Left && rect.Top >= work.Top && rect.Right <= work.Right && rect.Bottom <= work.Bottom);
                Check((NativeMethods.GetExtendedStyle(source.Handle) & NativeMethods.WsExTransparent) == 0);
                popup.IsOpen = false;
            });
            // This opt-in smoke test registers and immediately removes input without pumping messages.
            Test("raw keyboard registration resume and pause", () =>
            {
                model.AcceptNotice(true); Check(keyboard.IsRunning);
                model.IsLibrary = true; Check(keyboard.IsRunning);
                model.ToggleTrackingCommand.Execute(null); Check(!keyboard.IsRunning);
            });
            Test("privacy notice and embedded sprite load", () =>
            {
                var notice = new PrivacyWindow(); Check(notice.Content is not null);
                var image = new CharacterAssetService().Get(CharacterState.Idle); Check(image.IsFrozen);
                using var manifest=Application.GetResourceStream(AnimationResourceService.ResourceUri("animations.json"))!.Stream;
                Check(manifest.Length>0);
                var resourceService=AnimationResourceService.Shared;
                var sleeping=resourceService.Resolve(CharacterState.Sleeping);
                Check(sleeping.Frames[0].IsFrozen);
                var sleepingTyping=resourceService.Resolve(CharacterState.SleepingTyping);
                var definitions=JsonSerializer.Deserialize<TyperMan.Animation.AnimationManifest>(manifest,TyperMan.Animation.AnimationManifest.Json)!;
                if(definitions.Animations.ContainsKey("SleepingTyping"))
                    Equal("SleepingTyping",sleepingTyping.SourceState);
                else Check(ReferenceEquals(sleeping.Frames[0],sleepingTyping.Frames[0]));
                Check(sleepingTyping.Frames.All(frame=>frame.IsFrozen));
            });
            Test("new book dialog remains independently interactive while pinned", () =>
            {
                var dialog = new NewManuscriptWindow { Owner = main, Topmost = model.AlwaysOnTop };
                dialog.Show(); Pump();
                var style = NativeMethods.GetExtendedStyle(new WindowInteropHelper(dialog).Handle);
                Check((style & NativeMethods.WsExTransparent) == 0);
                Check(dialog.Model.CanBegin); Equal(7, ((System.Windows.Controls.WrapPanel)dialog.FindName("Genres")).Children.Count);
                dialog.Close();
            });
            Test("menu actions dismiss popup and pending prompt is consumed only on cog", () =>
            {
                var popup = (Popup)cog.FindName("SettingsPopup");
                popup.IsOpen = true; Pump(); model.IsPinned = !model.IsPinned; Check(!popup.IsOpen);
                popup.IsOpen = true; Pump(); model.AlwaysOnTop = !model.AlwaysOnTop; Check(!popup.IsOpen);
                int requests=0; model.NewBookRequested += () => requests++;
                model.Game.PendingNewManuscriptPrompt = true; Check(model.HandleCog()); Equal(1,requests);
                Check(!model.HandleCog()); model.NewBookCommand.Execute(null); Equal(2,requests);
            });
            Test("achievements cog toggles scene closes popup and back restores home", () =>
            {
                var popup=(Popup)cog.FindName("SettingsPopup");model.IsLibrary=true;popup.IsOpen=true;Pump();
                var button=(System.Windows.Controls.Button)cog.FindName("Achievements");button.Command.Execute(null);Pump();
                Check(!popup.IsOpen && model.IsAchievements && !model.IsLibrary && !model.IsHome);
                var scenes=(System.Windows.Controls.Grid)main.Content;
                var achievements=scenes.Children.OfType<AchievementsView>().Single();var home=scenes.Children.OfType<HomeView>().Single();
                Check(achievements.IsVisible && !home.IsVisible && !home.IsSpriteRunning);
                ((System.Windows.Controls.Button)cog.FindName("Back")).Command.Execute(null);Pump();Check(model.IsHome && home.IsVisible);
                button.Command.Execute(null);button.Command.Execute(null);Pump();Check(model.IsHome);
            });
            Test("real manuscript celebration finishes after pause", () =>
            {
                model.CreateBook("UI test", BookGenre.Poetry); model.IsLibrary=false;
                Check(model.Library.Count()==1); model.Character.Track(true);
                model.Game.Active!.CurrentGoalWordCount=4999;
                model.Progression.CountWord(); Pump();
                Equal(CharacterState.Celebration,model.CharacterState);
                model.Progression.CountWord(); Equal(1,model.Game.Active.CurrentGoalWordCount);
                model.AcceptNotice(false); Pump(); Equal(CharacterState.Celebration,model.CharacterState); WaitForDeveloperAnimationTimers(); Equal(CharacterState.Sleeping,model.CharacterState);
            });
            Test("both scenes render to developer previews", () =>
            {
                model.IsLibrary = false; Pump(); RenderPreview(main, cog, "home");
                model.IsLibrary = true; Pump(); RenderPreview(main, cog, "library");
            });
            Test("celebration expires and library never queues an old effect", () =>
            {
                model.IsLibrary=false; model.Character.Track(true);
                model.Game.Active!.CurrentGoalWordCount=model.Goal-1; model.Progression.CountWord(); Pump();
                var home=((System.Windows.Controls.Grid)main.Content).Children.OfType<HomeView>().Single();
                var sparkles=(System.Windows.Controls.Canvas)home.FindName("Sparkles");
                Check(sparkles.Children.Count==GameplayConfig.CelebrationParticles);
                var frame=new DispatcherFrame();
                var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(GameplayConfig.CelebrationMilliseconds+100) };
                timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;}; timer.Start(); Dispatcher.PushFrame(frame);
                Equal(0,sparkles.Children.Count); Equal(CharacterState.Idle,model.CharacterState);
                model.IsLibrary=true; model.Game.Active.CurrentGoalWordCount=model.Goal-1; model.Progression.CountWord(); Pump();
                WaitForDeveloperAnimationTimers(); model.IsLibrary=false; Pump(); Equal(0,sparkles.Children.Count); Equal(CharacterState.Idle,model.CharacterState);
            });
            Test("every embedded state and frame shares fixed square layout and identity transforms", () =>
            {
                model.IsLibrary=false; Pump();
                var home=((System.Windows.Controls.Grid)main.Content).Children.OfType<HomeView>().Single();
                var character=(System.Windows.Controls.Image)home.FindName("Character");
                var original=character.Source;
                var display=new Size(character.ActualWidth,character.ActualHeight);
                var anchor=character.TranslatePoint(new Point(0,0),main);
                var widget=new Size(main.ActualWidth,main.ActualHeight);
                using var player=new TyperMan.Animation.SpritePlayer();
                player.FrameChanged+=()=>character.Source=player.CurrentFrame;
                foreach(var state in Enum.GetValues<CharacterState>())
                {
                    var animation=AnimationResourceService.Shared.Resolve(state);
                    Equal(state.ToString(),animation.SourceState);
                    var clip=CharacterPlaybackPolicy.Configure(state,animation.Clip,CharacterAnimationConfig.Default);
                    player.Play(clip,animation.Frames,true);
                    foreach(var frame in animation.Frames)
                    {
                        var bitmap=(BitmapSource)frame;
                        Equal(256,bitmap.PixelWidth);Equal(256,bitmap.PixelHeight);
                        Check(Math.Abs(bitmap.DpiX-96)<.02 && Math.Abs(bitmap.DpiY-96)<.02);
                        player.AdvanceOnInput(); main.UpdateLayout();
                        Equal(CharacterRendering.DisplaySize,character.Width);Equal(CharacterRendering.DisplaySize,character.Height);
                        Equal(display,new Size(character.ActualWidth,character.ActualHeight));Equal(character.ActualWidth,character.ActualHeight);
                        Equal(Stretch.Uniform,character.Stretch);Equal(System.Windows.Controls.StretchDirection.Both,character.StretchDirection);
                        Equal(anchor,character.TranslatePoint(new Point(0,0),main));Equal(widget,new Size(main.ActualWidth,main.ActualHeight));
                        Check(character.RenderTransform.Value.IsIdentity && character.LayoutTransform.Value.IsIdentity);
                        Equal(BitmapScalingMode.HighQuality,RenderOptions.GetBitmapScalingMode(character));
                    }
                }
                character.Source=original;
            });
            Test("imported Typing is embedded and responds only to writing pulses", () =>
            {
                var imported=AnimationResourceService.Shared.Resolve(CharacterState.Typing);
                Equal("Typing",imported.SourceState);Equal(2,imported.Frames.Count);
                Check(imported.Frames.All(f=>f is BitmapSource && f.IsFrozen));
                model.IsLibrary=false;model.Settings.TrackingEnabled=true;model.Character.Track(true);Pump();
                var home=((System.Windows.Controls.Grid)main.Content).Children.OfType<HomeView>().Single();
                var character=(System.Windows.Controls.Image)home.FindName("Character");
                model.Input(InputCategory.WritingInput);Pump();var first=character.Source;
                Check(imported.Frames.Contains(first));Check(!home.IsSpriteRunning);
                model.Input(InputCategory.IgnoredInput);Check(ReferenceEquals(first,character.Source));
                model.Input(InputCategory.WritingInput);Check(!ReferenceEquals(first,character.Source));
                model.Input(InputCategory.WritingInput);Check(ReferenceEquals(first,character.Source));
                var frame=new DispatcherFrame();var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(200) };
                timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
                Check(ReferenceEquals(first,character.Source));Check(!home.IsSpriteRunning);
                RenderPreview(main,cog,"imported-typing");
                model.IsLibrary=true;Pump();model.Input(InputCategory.WritingInput);Check(!home.IsSpriteRunning);
                model.AcceptNotice(false);model.IsLibrary=false;Pump();Equal(CharacterState.Sleeping,model.CharacterState);
            });
            Test("internal developer commands close the menu and select existing animation resources", () =>
            {
                model.IsLibrary = false; model.IsPinned = true; model.Settings.TrackingEnabled = true; model.Character.Track(true);
                bool tracking = model.Settings.TrackingEnabled;
                var home = ((System.Windows.Controls.Grid)main.Content).Children.OfType<HomeView>().Single();
                var character = (System.Windows.Controls.Image)home.FindName("Character");
                var popup = (Popup)cog.FindName("SettingsPopup");
                foreach (var (name, state) in new[] {
                    ("TestResting", CharacterState.Resting),
                    ("TestSleeping", CharacterState.Sleeping),
                    ("TestIdle", CharacterState.Idle) })
                {
                    popup.IsOpen = true; Pump();
                    var command = name switch { "TestResting" => model.TestRestingCommand, "TestSleeping" => model.TestSleepingCommand, _ => model.TestIdleCommand };

                    command.Execute(null); Pump();
                    Check(!popup.IsOpen); Equal(state, model.CharacterState);
                    Check(AnimationResourceService.Shared.Resolve(state).Frames.Contains(character.Source));
                    Equal(tracking, model.Settings.TrackingEnabled);
                }
            });
            Test("internal near-goal command follows active manuscript eligibility", () =>
            {
                var manuscript = model.Game.Active!;
                manuscript.TargetWordCount = manuscript.EffectiveWordCount + 1;
                model.Progression.CountWord(); Pump();
                var popup = (Popup)cog.FindName("SettingsPopup");
                popup.IsOpen = true; Pump();
                var command = model.TestNearGoalCompletionCommand;
                Check(!command.CanExecute(null)); Check(!model.HasActiveManuscript);
                model.CreateBook("Near goal UI", BookGenre.Adventure); Pump();
                Check(command.CanExecute(null));

                command.Execute(null); Pump();
                Check(!popup.IsOpen); Equal(model.Goal - 10, model.ProgressValue);
                Check(model.ProgressText.StartsWith("4,990 / 5,000"));
            });
            manager.Dispose(); cog.Close(); main.Close();
        });
    }

    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    private static void RenderPreview(Window main, Window cog, string name)
    {
        // Render only our WPF visuals, never the desktop or another application's content.
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(new SolidColorBrush(Color.FromRgb(184, 194, 183)), null, new Rect(0, 0, 320, 280));
            drawing.DrawRectangle(new VisualBrush(main), null, new Rect(0, 0, 320, 280));
            drawing.DrawRectangle(new VisualBrush(cog), null, new Rect(282, 8, 30, 30));
        }
        var bitmap = new RenderTargetBitmap(640, 560, 192, 192, PixelFormats.Pbgra32); bitmap.Render(visual);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var path = Path.Combine(Environment.CurrentDirectory, ".tools", "previews"); Directory.CreateDirectory(path);
        using var output = File.Create(Path.Combine(path, name + ".png")); encoder.Save(output);
    }
    private static int Count(params InputCategory[] inputs) { var words = new WordCountingService(); int count = 0; words.WordCounted += () => count++; foreach (var input in inputs) words.Process(input); return count; }
    private static void Equal<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}; got {actual}."); }
    private static void Check(bool condition) { if (!condition) throw new Exception("Assertion failed."); }
    private static void Test(string name, Action action)
    {
        try { action(); _passed++; Console.WriteLine($"PASS {name}"); }
        catch (Exception ex) { _failed++; Console.WriteLine($"FAIL {name}: {ex.Message}"); }
    }
    private static void WithTemp(Action<string> action)
    {
        var directory = Path.Combine(Path.GetTempPath(), "TyperMan.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try { action(directory); }
        finally { Directory.Delete(directory, true); }
    }
}


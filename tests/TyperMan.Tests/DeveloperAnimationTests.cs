using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using TyperMan.Core;
using TyperMan.Services;
using TyperMan.ViewModels;

namespace TyperMan.Tests;
internal static partial class Program
{
    private static void DeveloperAnimationTests()
    {
        Test("manual entry continues ordinary input and celebration restoration", () =>
        {
            using var controller = new CharacterStateController();
            controller.Track(true);
            controller.TriggerDeveloperState(CharacterState.Sleeping);
            int pulses = 0; controller.WritingPulse += () => pulses++;
            controller.Type(); Equal(CharacterState.SleepingTyping, controller.State); Equal(1, pulses);
            controller.TriggerDeveloperState(CharacterState.Resting);
            controller.Celebrate(); controller.Type();
            WaitForDeveloperAnimationTimers();
            Equal(CharacterState.Resting, controller.State);
            controller.Track(false); Equal(CharacterState.Sleeping, controller.State);
            controller.TriggerDeveloperState(CharacterState.Idle); Equal(CharacterState.Sleeping, controller.State);
            controller.Track(true); Equal(CharacterState.Idle, controller.State);
        });
        Test("idle entry respects active celebration", () =>
        {
            using var controller = new CharacterStateController(); controller.Track(true);
            controller.TriggerDeveloperState(CharacterState.Sleeping); controller.Type();
            controller.TriggerDeveloperState(CharacterState.Idle); Equal(CharacterState.Idle, controller.State);
            controller.TriggerDeveloperState(CharacterState.Resting); controller.Celebrate();
            controller.TriggerDeveloperState(CharacterState.Idle); Equal(CharacterState.Celebration, controller.State);
            controller.Track(false); Equal(CharacterState.Celebration, controller.State);
        });
        WithTemp(directory =>
        {
            Test("developer commands dismiss menu without changing settings or gameplay", () =>
            {
                using var model = new MainViewModel(new PersistenceService(directory));
                model.Settings.TrackingEnabled = true; model.Character.Track(true);
                model.CreateBook("Visual test", BookGenre.Poetry);
                int closes = 0; model.MenuCloseRequested += () => closes++;
                string settings = JsonSerializer.Serialize(model.Settings);
                string game = JsonSerializer.Serialize(model.Game);
                model.TestSleepingCommand.Execute(null); Equal(CharacterState.Sleeping, model.CharacterState);
                model.TestRestingCommand.Execute(null); Equal(CharacterState.Resting, model.CharacterState);
                model.TestIdleCommand.Execute(null); Equal(CharacterState.Idle, model.CharacterState);
                Equal(3, closes); Equal(settings, JsonSerializer.Serialize(model.Settings)); Equal(game, JsonSerializer.Serialize(model.Game));
            });
            Test("words and manuscript completion continue after manual entry; state is not saved", () =>
            {
                string path = Path.Combine(directory, "progress");
                using (var model = new MainViewModel(new PersistenceService(path)))
                {
                    model.Settings.HasAcceptedTrackingNotice = true;
                    model.Settings.TrackingEnabled = true; model.Character.Track(true);
                    model.CreateBook("Complete while resting", BookGenre.Poetry);
                    var manuscript = model.Game.Active!;
                    manuscript.TargetWordCount = 2; manuscript.WritingGoalSize = 2;
                    model.TestRestingCommand.Execute(null);
                    for (int i = 0; i < 3; i++) { model.Input(InputCategory.WritingInput); model.Input(InputCategory.Space); }
                    Equal(CharacterState.Celebration, model.CharacterState);
                    Check(model.Settings.TrackingEnabled);
                    Equal(3L, model.Game.LifetimeWordCount); Equal(1L, model.Game.LifetimeCompletedGoalCount);
                    Equal(1L, model.Game.LifetimeCompletedManuscriptCount); Equal(1L, model.Game.CurrentUnassignedWordCount);
                    Equal(ManuscriptStatus.AwaitingEditor, manuscript.Status); Check(model.Game.Active is null);
                    Check(model.Flush());
                }
                using var restarted = new MainViewModel(new PersistenceService(path));
                restarted.Character.Track(true);
                Equal(CharacterState.Idle, restarted.CharacterState);
                Equal(3L, restarted.Game.LifetimeWordCount);
                Check(!File.ReadAllText(Path.Combine(path, "settings.json")).Contains("Override"));
                Check(!File.ReadAllText(Path.Combine(path, "gameplay.json")).Contains("Override"));
            });
        });
    }
    private static void WaitForDeveloperAnimationTimers()
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(GameplayConfig.CelebrationMilliseconds + 150) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start(); Dispatcher.PushFrame(frame);
    }
}


using System.IO;
using System.Text.Json;
using TyperMan.Core;
using TyperMan.ViewModels;

namespace TyperMan.Tests;
internal static partial class Program
{
    private static void DeveloperProgressTests()
    {
        WithTemp(directory =>
        {
            Test("near-goal command adds only the difference, updates UI and saves immediately", () =>
            {
                string path = Path.Combine(directory, "ordinary");
                using var model = new MainViewModel(new PersistenceService(path));
                model.CreateBook("Near goal", BookGenre.Fantasy);
                for (int i = 0; i < 123; i++) model.Progression.CountWord();
                int closed = 0, celebrated = 0, uiChanged = 0;
                model.MenuCloseRequested += () => closed++;
                model.CelebrationRequested += () => celebrated++;
                model.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(model.ProgressValue)) uiChanged++; };
                string settings = JsonSerializer.Serialize(model.Settings);
                model.TestNearGoalCompletionCommand.Execute(null);
                Equal(4990, model.ProgressValue); Equal(5000, model.Goal);
                Equal(4990L, model.Game.LifetimeWordCount); Equal(0L, model.Game.LifetimeCompletedGoalCount);
                Equal(0, model.Game.Active!.CompletedGoalWordCount); Equal(0, celebrated);
                Equal(1, closed); Equal(1, uiChanged); Equal(settings, JsonSerializer.Serialize(model.Settings));
                var saved = new PersistenceService(path).Load("gameplay.json", () => new GameplayState());
                Equal(4990, saved.Active!.CurrentGoalWordCount); Equal(4990L, saved.LifetimeWordCount);
                string before = JsonSerializer.Serialize(model.Game);
                model.TestNearGoalCompletionCommand.Execute(null); Equal(before, JsonSerializer.Serialize(model.Game));
                model.Progression.CountWord();
                before = JsonSerializer.Serialize(model.Game);
                model.TestNearGoalCompletionCommand.Execute(null); Equal(before, JsonSerializer.Serialize(model.Game));
            });
            Test("near-goal command leaves final ten words to normal input and goal completion", () =>
            {
                using var model = new MainViewModel(new PersistenceService(Path.Combine(directory, "complete")));
                model.CreateBook("Goal test", BookGenre.Drama);
                model.Settings.TrackingEnabled = true; model.Character.Track(true);
                int celebrated = 0; model.CelebrationRequested += () => celebrated++;
                model.TestNearGoalCompletionCommand.Execute(null);
                for (int i = 0; i < 9; i++) { model.Input(InputCategory.WritingInput); model.Input(InputCategory.Space); }
                Equal(4999, model.ProgressValue); Equal(0, celebrated);
                model.Input(InputCategory.WritingInput); model.Input(InputCategory.Space);
                Equal(0, model.ProgressValue); Equal(1, celebrated); Equal(CharacterState.Celebration, model.CharacterState);
                Equal(5000, model.Game.Active!.CompletedGoalWordCount); Equal(1, model.Game.Active.CompletedGoalCount);
                Equal(5000L, model.Game.LifetimeWordCount);
                var saved = new PersistenceService(Path.Combine(directory, "complete")).Load("gameplay.json", () => new GameplayState());
                Equal(0, saved.Active!.CurrentGoalWordCount); Equal(1L, saved.LifetimeCompletedGoalCount);
            });
            Test("near-goal command supports smaller final goals and disables after manuscript completion", () =>
            {
                using var model = new MainViewModel(new PersistenceService(Path.Combine(directory, "final")));
                int eligibilityChanges = 0; model.TestNearGoalCompletionCommand.CanExecuteChanged += (_, _) => eligibilityChanges++;
                Check(!model.TestNearGoalCompletionCommand.CanExecute(null));
                model.TestNearGoalCompletionCommand.Execute(null); Equal(0L, model.Game.LifetimeWordCount);
                model.CreateBook("Short final goal", BookGenre.Poetry);
                model.Game.Active!.WritingGoalSize = 40; model.Game.Active.TargetWordCount = 65;
                for (int i = 0; i < 40; i++) model.Progression.CountWord();
                Equal(25, model.Goal); Check(model.TestNearGoalCompletionCommand.CanExecute(null)); model.Character.Track(true);
                int celebrated = 0; model.CelebrationRequested += () => celebrated++;
                model.TestNearGoalCompletionCommand.Execute(null);
                Equal(15, model.ProgressValue); Equal(55L, model.Game.LifetimeWordCount); Equal(0, celebrated);
                for (int i = 0; i < 10; i++) model.Progression.CountWord();
                Equal(1, celebrated); Equal(1L, model.Game.LifetimeCompletedManuscriptCount);
                Check(!model.TestNearGoalCompletionCommand.CanExecute(null)); Equal(2, eligibilityChanges);
                Equal(ManuscriptStatus.AwaitingEditor, model.Game.Manuscripts[0].Status);
                model.TestNearGoalCompletionCommand.Execute(null); Equal(65L, model.Game.LifetimeWordCount);
                Equal(0L, model.Game.LifetimeUnassignedWordCount);
            });
            Test("near-goal command never adds words to a goal of ten words or fewer", () =>
            {
                using var model = new MainViewModel(new PersistenceService(Path.Combine(directory, "tiny")));
                model.CreateBook("Tiny goal", BookGenre.Poetry);
                foreach (int size in new[] { 1, 7, 10 })
                {
                    model.Game.Active!.WritingGoalSize = size;
                    model.TestNearGoalCompletionCommand.Execute(null);
                    Equal(0, model.ProgressValue); Equal(0L, model.Game.LifetimeWordCount);
                }
            });
        });
    }
}


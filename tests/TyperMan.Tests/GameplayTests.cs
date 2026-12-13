using TyperMan.Core;
using TyperMan.ViewModels;
using TyperMan.Services;
using System.IO;
namespace TyperMan.Tests;
internal static partial class Program
{
    private static void GameplayTests()
    {
        Test("all seven genre targets and zero creation progress", () =>
        {
            int[] targets = [95000,70000,60000,70000,75000,50000,80000];
            foreach (BookGenre genre in Enum.GetValues<BookGenre>())
            {
                var service = new ManuscriptProgressionService(new());
                var m = service.Create("  Book  ", genre);
                Equal(targets[(int)genre], m.TargetWordCount); Equal(5000, m.WritingGoalSize);
                Equal(0, m.EffectiveWordCount); Equal("Book", m.Title); Check(m.CreatedAt != default);
                bool rejected = false; try { service.Create("Other", genre); } catch (InvalidOperationException) { rejected = true; } Check(rejected);
            }
        });
        Test("empty titles rejected", () => { bool rejected = false; try { new ManuscriptProgressionService(new()).Create("  ", BookGenre.Fantasy); } catch (ArgumentException) { rejected = true; } Check(rejected); });
        Test("title suggestions and manual edits respect genre changes", () =>
        {
            foreach (BookGenre genre in Enum.GetValues<BookGenre>())
                for (int i=0;i<30;i++) Check(!string.IsNullOrWhiteSpace(BookTitleGenerator.Generate(genre)));
            var model = new NewManuscriptViewModel { Title = "My own title", Genre = BookGenre.Poetry };
            Equal("My own title", model.Title); model.Randomize(); Check(model.Title != "My own title"); Check(model.CanBegin);
            model.Title = " "; Check(!model.CanBegin);
        });
        Test("4999 then 5000 commits once and next word starts next goal", () =>
        {
            var state = new GameplayState(); var service = new ManuscriptProgressionService(state); var m = service.Create("Book", BookGenre.Fantasy);
            int celebrations = 0; service.GoalCompleted += () => celebrations++;
            for(int i=0;i<4999;i++) service.CountWord();
            Equal(0, m.CompletedGoalCount); Equal(4999, m.CurrentGoalWordCount);
            service.CountWord(); Equal(1, celebrations); Equal(5000, m.CompletedGoalWordCount); Equal(0, m.CurrentGoalWordCount);
            service.CountWord(); Equal(1, m.CurrentGoalWordCount); Equal(5001L, state.LifetimeWordCount); Equal(1L, state.LifetimeCompletedGoalCount);
        });
        foreach(var genre in new[] { BookGenre.Fantasy, BookGenre.ScienceFiction, BookGenre.Poetry })
        Test(genre + " completion persists editor status and only one final celebration", () =>
        {
            var state = new GameplayState(); var service = new ManuscriptProgressionService(state); var m = service.Create("Book", genre);
            int goals=0; service.GoalCompleted += () => goals++;
            for(int i=0;i<m.TargetWordCount;i++) service.CountWord();
            Equal(m.TargetWordCount/5000, goals); Equal(ManuscriptStatus.AwaitingEditor, m.Status); Check(m.CompletedAt.HasValue && m.SentToEditorAt.HasValue);
            Check(state.Active is null && state.PendingNewManuscriptPrompt); Equal(1L,state.LifetimeCompletedManuscriptCount);
            service.CountWord(); Equal(1L,state.CurrentUnassignedWordCount); Equal(m.TargetWordCount/5000,goals);
            var next=service.Create("Next",genre); Equal(0,next.EffectiveWordCount); Equal(1L,state.LifetimeUnassignedWordCount); Check(!state.PendingNewManuscriptPrompt);
        });
        Test("non-divisible target has a smaller final goal", () =>
        {
            var state=new GameplayState(); var service=new ManuscriptProgressionService(state); var m=service.Create("Book",BookGenre.Drama); m.TargetWordCount=72000;
            for(int i=0;i<70000;i++) service.CountWord(); Equal(2000,m.CurrentGoalTarget);
            for(int i=0;i<2000;i++) service.CountWord(); Equal(72000,m.CompletedGoalWordCount); Equal(15,m.CompletedGoalCount);
        });
        Test("unassigned writing never celebrates or transfers", () =>
        {
            var state=new GameplayState(); var service=new ManuscriptProgressionService(state); int goals=0; service.GoalCompleted+=()=>goals++;
            for(int i=0;i<5100;i++) service.CountWord(); Equal(5100L,state.LifetimeWordCount); Equal(5100L,state.CurrentUnassignedWordCount); Equal(0,goals);
            var m=service.Create("New",BookGenre.Mystery); Equal(0,m.EffectiveWordCount);
        });
        WithTemp(directory =>
        {
            Test("single-document restart preserves partial goals and milestones", () =>
            {
                var store=new PersistenceService(directory); var state=new GameplayState(); var service=new ManuscriptProgressionService(state);
                service.Create("Persisted",BookGenre.Poetry); for(int i=0;i<5100;i++) service.CountWord();
                Check(store.Save("gameplay.json",state)); var restored=store.Load("gameplay.json",()=>new GameplayState());
                Equal(100,restored.Active!.CurrentGoalWordCount); Equal(5000,restored.Active.CompletedGoalWordCount);
                new ManuscriptProgressionService(restored).CountWord(); Equal(101,restored.Active.CurrentGoalWordCount); Equal(1L,restored.LifetimeCompletedGoalCount);
                for(int i=5101;i<50000;i++) new ManuscriptProgressionService(restored).CountWord();
                Check(store.Save("gameplay.json",restored)); restored=store.Load("gameplay.json",()=>new GameplayState());
                Check(restored.PendingNewManuscriptPrompt && restored.Active is null); Equal(ManuscriptStatus.AwaitingEditor,restored.Manuscripts[0].Status);
            });
            Test("legacy migration preserves totals and removes demos", () =>
            {
                var state=GameplayState.Migrate(new WritingProgress { LifetimeWordCount=4200,CurrentSessionWordCount=1200,CompletedSessionCount=1 },Manuscript.CreateDemos(DateTimeOffset.Now));
                Equal(4200L,state.LifetimeWordCount); Equal(1200L,state.CurrentUnassignedWordCount); Equal(0,state.Manuscripts.Count); Check(state.Active is null);
            });
            Test("fresh launch cancelled prompt and active restart states", () =>
            {
                using var model=new MainViewModel(new PersistenceService(Path.Combine(directory,"startup")));
                Check(!model.Game.HasCompletedFirstLaunch); model.CompleteFirstLaunch(); model.CreateBook("Saved",BookGenre.Adventure);
                using var restored=new MainViewModel(new PersistenceService(Path.Combine(directory,"startup")));
                Check(restored.Game.HasCompletedFirstLaunch && restored.HasActiveManuscript); Equal(5000,restored.Goal);
            });
            Test("dialog input and paused input cannot count", () =>
            {
                using var model=new MainViewModel(new PersistenceService(Path.Combine(directory,"input")));
                model.Settings.TrackingEnabled=true; model.SetDialogOpen(true); model.Input(InputCategory.WritingInput); model.Input(InputCategory.Space);
                Equal(0L,model.Game.LifetimeWordCount); model.SetDialogOpen(false);
                model.Input(InputCategory.WritingInput); model.SetDialogOpen(true); model.SetDialogOpen(false); model.Input(InputCategory.Space); Equal(0L,model.Game.LifetimeWordCount);
                model.Settings.TrackingEnabled=false; model.Input(InputCategory.WritingInput); model.Input(InputCategory.Space); Equal(0L,model.Game.LifetimeWordCount);
            });
            Test("reset deletes owned data and blocks shutdown saves, leaves sibling files", () =>
            {
                var root=Path.Combine(directory,"reset"); Directory.CreateDirectory(root); var unrelated=Path.Combine(root,"keep.txt"); File.WriteAllText(unrelated,"keep");
                var path=Path.Combine(root,"TyperMan");
                using(var model=new MainViewModel(new PersistenceService(path)))
                {
                    model.CreateBook("Reset me",BookGenre.Romance); File.WriteAllText(Path.Combine(path,"backup.json"),"{}");
                    model.MarkDirty(); model.FactoryReset(); model.MarkDirty(); model.Flush(); Check(!Directory.Exists(path));
                }
                Check(!Directory.Exists(path)); Check(File.Exists(unrelated));
                using var fresh=new MainViewModel(new PersistenceService(path)); Check(!fresh.Game.HasCompletedFirstLaunch && !fresh.Settings.HasAcceptedTrackingNotice);
            });
            Test("reset refuses unrelated directory", () =>
            {
                var store=new PersistenceService(directory); store.DisableSaving(); bool refused=false;
                try { store.DeleteApplicationData(); } catch(InvalidOperationException) { refused=true; } Check(refused); Check(Directory.Exists(directory));
            });
        });
        Test("pause forces sleep outside celebration", () =>
        {
            using var character=new CharacterStateController(); character.Track(true); character.Type(); Equal(CharacterState.Typing,character.State);
            character.Track(false); Equal(CharacterState.Sleeping,character.State);
            character.Type(); character.Celebrate(); Equal(CharacterState.Sleeping,character.State); character.Track(true); Equal(CharacterState.Idle,character.State);
        });
    }
}


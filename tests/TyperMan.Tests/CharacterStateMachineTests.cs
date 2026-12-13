using TyperMan.Core;
using TyperMan.Services;
using TyperMan.Animation;

namespace TyperMan.Tests;
internal static partial class Program
{
    private sealed class AnimationClock : IDisposable
    {
        public double Now;
        public int Roll;
        public readonly CharacterAnimationStateMachine Machine;
        public AnimationClock(int roll = 0)
        {
            // Explicit fixture timings: developer tuning of production defaults must not
            // invalidate regression scenarios with their own documented durations.
            Roll = roll; Machine = new(() => Now, () => Roll, new CharacterAnimationConfig
            { SpeedTypingActivationMs=120000, IdleDecisionIntervalMs=20000, SleepingTypingWakeWords=15 }); Machine.Track(true);
        }
        public void Advance(int ms) { Now += ms; Machine.ProcessTime(); }
        public void WriteFor(int seconds)
        {
            Machine.Type();
            for (int i = 0; i < seconds; i++) { Now += 1000; Machine.Type(); Machine.ProcessTime(); }
        }
        public void Words(int count) { for (int i = 0; i < count; i++) { Machine.Type(); Machine.WordCompleted(); } }
        public void Dispose() => Machine.Dispose();
    }
    private static void CharacterStateMachineTests()
    {
        Test("animation configuration rejects invalid durations and probabilities", () =>
        {
            CharacterAnimationConfig.Default.Validate();
            Throws(() => (CharacterAnimationConfig.Default with { IdleRemainPercent = 51 }).Validate());
            Throws(() => (CharacterAnimationConfig.Default with { RestingRemainPercent = -1, RestingIdlePercent = 101 }).Validate());
            Throws(() => (CharacterAnimationConfig.Default with { CelebrationDurationMs = 2001 }).Validate());
            Throws(() => (CharacterAnimationConfig.Default with { TypingInactivityMs = 0 }).Validate());
            Throws(() => (CharacterAnimationConfig.Default with { IdleFramesPerSecond = double.NaN }).Validate());
        });
        Test("runtime playback sets idle and celebration to 2 FPS without mutating manifest", () =>
        {
            var source = Clip(AnimationLoopMode.Loop, 2);
            int duration = source.Frames[0].DurationMs;
            foreach (var state in new[] { CharacterState.Idle, CharacterState.Celebration })
            {
                var clip = CharacterPlaybackPolicy.Configure(state, source, CharacterAnimationConfig.Default);
                Check(clip.Frames.All(f => f.DurationMs == 500));
                Equal(source.Frames[0].Resource, clip.Frames[0].Resource);
                Equal(state == CharacterState.Idle ? AnimationLoopMode.Loop : AnimationLoopMode.HoldLastFrame, clip.LoopMode);
            }
            Equal(duration, CharacterPlaybackPolicy.Configure(CharacterState.Sleeping, source, CharacterAnimationConfig.Default).Frames[0].DurationMs);
            Equal(1333, CharacterPlaybackPolicy.Configure(CharacterState.Resting, source, CharacterAnimationConfig.Default).Frames[0].DurationMs);
            Equal(duration, CharacterPlaybackPolicy.Configure(CharacterState.Resting, source, CharacterAnimationConfig.Default with { RestingFrameDurationMs = null }).Frames[0].DurationMs);
            Equal(duration, source.Frames[0].DurationMs);
        });
        Test("startup typing inactivity and latest timestamp reject stale deadlines", () =>
        {
            using var c = new AnimationClock(); var m = c.Machine;
            Equal(CharacterState.Idle, m.State); Equal(20000d, m.NextDeadlineMs!.Value);
            m.Type(); Equal(CharacterState.Typing, m.State);
            c.Now = 1500; m.Type(); m.ProcessTime(); Equal(CharacterState.Typing, m.State);
            c.Advance(1499); Equal(CharacterState.Typing, m.State);
            c.Advance(1); Equal(CharacterState.Idle, m.State); Equal(23000d, m.NextDeadlineMs!.Value);
            m.TriggerDeveloperState(CharacterState.Resting); c.Advance(30000);
            Equal(CharacterState.Resting, m.State); Equal(c.Now + 20000, m.NextDeadlineMs!.Value);
        });
        Test("120 seconds uninterrupted typing enters speed then fresh inactivity stages", () =>
        {
            using var c = new AnimationClock(); var m = c.Machine;
            c.WriteFor(119); Equal(CharacterState.Typing, m.State);
            // The transition deadline fires even without another key at exactly 120 seconds.
            c.Advance(1000); Equal(CharacterState.SpeedTyping, m.State);
            c.Advance(2999); Equal(CharacterState.SpeedTyping, m.State);
            c.Advance(1); Equal(CharacterState.Typing, m.State);
            c.Advance(1499); Equal(CharacterState.Typing, m.State);
            c.Advance(1); Equal(CharacterState.Idle, m.State);
        });
        Test("90 seconds followed by a pause cannot accumulate sustained typing time", () =>
        {
            using var c = new AnimationClock(); c.WriteFor(90); c.Advance(2000);
            Equal(CharacterState.Idle, c.Machine.State);
            c.WriteFor(119); Equal(CharacterState.Typing, c.Machine.State);
            c.Advance(1000); Equal(CharacterState.SpeedTyping, c.Machine.State);
        });
        foreach (var (roll, state) in new[] { (0, CharacterState.Idle), (49, CharacterState.Idle),
            (50, CharacterState.Resting), (79, CharacterState.Resting), (80, CharacterState.Sleeping), (99, CharacterState.Sleeping) })
            Test($"idle random boundary {roll} selects {state} only at twenty seconds", () =>
            {
                using var c = new AnimationClock(roll); int changes = 0; c.Machine.Changed += () => changes++;
                c.Advance(19999); Equal(CharacterState.Idle, c.Machine.State); Equal(0, changes);
                c.Advance(1); Equal(state, c.Machine.State);
                Equal(state == CharacterState.Idle ? 0 : 1, changes);
                if (state == CharacterState.Idle) Equal(40000d, c.Machine.NextDeadlineMs!.Value);
            });
        Test("rest decisions stay without restarting playback or return idle; input cancels decision", () =>
        {
            using var c = new AnimationClock(50); c.Advance(20000); var m = c.Machine;
            Equal(CharacterState.Resting, m.State); int changes = 0; m.Changed += () => changes++;
            c.Roll = 49; c.Advance(19999); Equal(0, changes); c.Advance(1); Equal(0, changes);
            Equal(CharacterState.Resting, m.State); Equal(60000d, m.NextDeadlineMs!.Value);
            c.Roll = 50; c.Advance(20000); Equal(CharacterState.Idle, m.State);
            c.Advance(20000); Equal(CharacterState.Resting, m.State);
            m.Type(); Equal(CharacterState.Typing, m.State); Equal(c.Now + 1500, m.NextDeadlineMs!.Value);
        });
        Test("natural sleep has no decision timer and drowsy wake counts words rather than keys", () =>
        {
            using var c = new AnimationClock(99); c.Advance(20000); var m = c.Machine;
            Equal(CharacterState.Sleeping, m.State); Check(m.NextDeadlineMs is null);
            c.Advance(1000000); Equal(CharacterState.Sleeping, m.State);
            for (int i = 0; i < 100; i++) m.Type();
            Equal(CharacterState.SleepingTyping, m.State);
            c.Words(14); Equal(CharacterState.SleepingTyping, m.State);
            c.Words(1); Equal(CharacterState.Typing, m.State);
        });
        Test("twelve drowsy words then inactivity and five words reset the temporary count", () =>
        {
            using var c = new AnimationClock(99); c.Advance(20000); c.Words(12);
            c.Advance(1500); Equal(CharacterState.Sleeping, c.Machine.State);
            c.Words(5); Equal(CharacterState.SleepingTyping, c.Machine.State);
            c.Words(10); Equal(CharacterState.Typing, c.Machine.State);
        });
        foreach (var previous in new[] { CharacterState.Idle, CharacterState.Typing, CharacterState.SpeedTyping,
            CharacterState.Resting, CharacterState.Sleeping, CharacterState.SleepingTyping })
            Test($"celebration protects two seconds then restores {previous} with fresh timers", () =>
            {
                using var c = new AnimationClock(previous == CharacterState.Resting ? 50 : 99); var m = c.Machine;
                if (previous == CharacterState.Typing) m.Type();
                if (previous == CharacterState.SpeedTyping) c.WriteFor(120);
                if (previous is CharacterState.Sleeping or CharacterState.Resting or CharacterState.SleepingTyping) c.Advance(20000);
                if (previous == CharacterState.SleepingTyping) c.Words(14);
                Equal(previous, m.State); Check(m.Celebrate()); double end = c.Now + 2000;
                c.Advance(1000); m.Type(); m.WordCompleted(); Check(!m.Celebrate());
                Equal(end, m.NextDeadlineMs!.Value);
                c.Advance(999); Equal(CharacterState.Celebration, m.State);
                c.Advance(1); Equal(previous, m.State);
                if (previous == CharacterState.SleepingTyping) { c.Words(1); Equal(previous, m.State); }
                if (previous == CharacterState.SpeedTyping) Equal(c.Now + 3000, m.NextDeadlineMs!.Value);
                if (previous == CharacterState.Typing) Equal(c.Now + 1500, m.NextDeadlineMs!.Value);
            });
        Test("tracking pause prevents wake and wins immediately after active celebration", () =>
        {
            using var c = new AnimationClock(); var m = c.Machine; m.Type(); m.Celebrate(); m.Track(false);
            m.Type(); m.WordCompleted(); m.TriggerDeveloperState(CharacterState.Resting);
            Equal(CharacterState.Celebration, m.State); c.Advance(2000); Equal(CharacterState.Sleeping, m.State);
            m.Type(); Check(!m.Celebrate()); c.Advance(100000); Equal(CharacterState.Sleeping, m.State);
            Check(m.NextDeadlineMs is null); m.Track(true); Equal(CharacterState.Idle, m.State);
        });
        Test("manual natural sleeping wakes, falls asleep and resets drowsy word counts", () =>
        {
            using var c = new AnimationClock(); var m = c.Machine;
            m.TriggerDeveloperState(CharacterState.Sleeping); Check(m.NextDeadlineMs is null);
            c.Words(12); Equal(CharacterState.SleepingTyping, m.State);
            c.Advance(1500); Equal(CharacterState.Sleeping, m.State);
            c.Words(5); Equal(CharacterState.SleepingTyping, m.State);
            m.TriggerDeveloperState(CharacterState.Sleeping); c.Words(14); Equal(CharacterState.SleepingTyping, m.State);
            c.Words(1); Equal(CharacterState.Typing, m.State);
            c.Advance(1500); Equal(CharacterState.Idle, m.State);
        });
        foreach(var state in new[]{CharacterState.Idle,CharacterState.Resting})
        Test($"manual {state} resets even on re-entry and continues random and input transitions", () =>
        {
            using var c = new AnimationClock(); var m = c.Machine;
            m.TriggerDeveloperState(state); c.Advance(19000);
            int entries=0; m.Changed+=()=>entries++;
            m.TriggerDeveloperState(state); Equal(1,entries); Equal(c.Now+20000,m.NextDeadlineMs!.Value);
            c.Advance(1000); Equal(state,m.State); Equal(1,entries);
            c.Advance(19000); Equal(state,m.State); Equal(1,entries);
            c.Roll=99; c.Advance(20000);
            Equal(state==CharacterState.Idle?CharacterState.Sleeping:CharacterState.Idle,m.State);
            m.TriggerDeveloperState(state); m.Type(); Equal(CharacterState.Typing,m.State);
            c.WriteFor(120); Equal(CharacterState.SpeedTyping,m.State);
        });
        Test("manual commands cannot interrupt extend or queue behind celebration or wake paused tracking", () =>
        {
            using var c=new AnimationClock(); var m=c.Machine;
            m.Type(); m.Celebrate(); double deadline=m.NextDeadlineMs!.Value;
            foreach(var state in new[]{CharacterState.Sleeping,CharacterState.Resting,CharacterState.Idle})
            { m.TriggerDeveloperState(state); Equal(CharacterState.Celebration,m.State); Equal(deadline,m.NextDeadlineMs!.Value); }
            c.Advance(2000); Equal(CharacterState.Typing,m.State);
            m.Track(false);
            foreach(var state in new[]{CharacterState.Sleeping,CharacterState.Resting,CharacterState.Idle})
            { m.TriggerDeveloperState(state); m.Type(); Equal(CharacterState.Sleeping,m.State); Check(m.NextDeadlineMs is null); }
            m.Track(true); Equal(CharacterState.Idle,m.State);
        });
        Test("all three typing states emit frame pulses only for activity", () =>
        {
            using var c = new AnimationClock(99); var m = c.Machine; int pulses = 0; m.WritingPulse += () => pulses++;
            m.Type(); Equal(1, pulses); c.Advance(500); Equal(1, pulses);
            c.WriteFor(120); Equal(CharacterState.SpeedTyping, m.State); int before = pulses;
            c.Advance(500); Equal(before, pulses); m.Type(); Equal(before + 1, pulses);
            m.Track(false); m.Track(true); c.Advance(20000); m.Type(); Equal(CharacterState.SleepingTyping, m.State);
            before = pulses; c.Advance(500); Equal(before, pulses); m.Type(); Equal(before + 1, pulses);
            m.Celebrate(); m.Type(); Equal(before + 1, pulses);
            Check(CharacterAnimationConfig.IsKeypressDriven(CharacterState.Typing));
            Check(CharacterAnimationConfig.IsKeypressDriven(CharacterState.SpeedTyping));
            Check(CharacterAnimationConfig.IsKeypressDriven(CharacterState.SleepingTyping));
        });
        Test("word service and progression continue unchanged through drowsy writing and celebration", () =>
        {
            using var c = new AnimationClock(99); c.Advance(20000); var m = c.Machine;
            var game = new GameplayState(); var progress = new ManuscriptProgressionService(game);
            progress.Create("Animation integration", BookGenre.Poetry); game.Active!.WritingGoalSize = 20;
            var words = new WordCountingService(); words.TypingActivity += m.Type;
            words.WordCounted += progress.CountWord; words.WordCounted += m.WordCompleted;
            progress.GoalCompleted += () => m.Celebrate();
            for (int i = 0; i < 25; i++) { words.Process(InputCategory.WritingInput); words.Process(InputCategory.Space); }
            Equal(25L, game.LifetimeWordCount); Equal(1L, game.LifetimeCompletedGoalCount);
            Equal(5, game.Active.CurrentGoalWordCount); Equal(CharacterState.Celebration, m.State);
            c.Advance(2000); Equal(CharacterState.Typing, m.State);
            c.Advance(1500); Equal(CharacterState.Idle, m.State); c.Advance(20000);
            Equal(25L, game.LifetimeWordCount); Equal(5, game.Active.CurrentGoalWordCount);
        });
        Test("disposal cancels deadlines and ignores all future events", () =>
        {
            using var c = new AnimationClock(); var m = c.Machine; m.Celebrate(); m.Dispose();
            int changes = 0; m.Changed += () => changes++;
            c.Advance(100000); m.Type(); m.WordCompleted(); m.Track(false); m.TriggerDeveloperState(CharacterState.Idle);
            Check(!m.Celebrate()); Check(m.NextDeadlineMs is null); Equal(0, changes);
        });
    }
}

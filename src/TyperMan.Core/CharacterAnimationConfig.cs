namespace TyperMan.Core;

public sealed record CharacterAnimationConfig
{
    public const int DefaultCelebrationDurationMs = 2000;
    public static CharacterAnimationConfig Default { get; } = new();
    public double IdleFramesPerSecond { get; init; } = 2;
    public int TypingInactivityMs { get; init; } = 1500;
    public int SpeedTypingActivationMs { get; init; } = 100000;
    public int SpeedTypingInactivityMs { get; init; } = 3000;
    public int IdleDecisionIntervalMs { get; init; } = 18000;
    public int RestingDecisionIntervalMs { get; init; } = 20000;
    public int SleepingTypingInactivityMs { get; init; } = 1500;
    public int SleepingTypingWakeWords { get; init; } = 10;
    public double CelebrationFramesPerSecond { get; init; } = 2;
    public int CelebrationDurationMs { get; init; } = DefaultCelebrationDurationMs;
    public int IdleRemainPercent { get; init; } = 50;
    public int IdleRestPercent { get; init; } = 30;
    public int IdleSleepPercent { get; init; } = 20;
    public int RestingRemainPercent { get; init; } = 50;
    public int RestingIdlePercent { get; init; } = 50;
    // Null retains the imported manifest durations.
    public int? SleepingFrameDurationMs { get; init; }
    public int? RestingFrameDurationMs { get; init; } = (int)Math.Round(1000 / 0.75); // 0.75 FPS (~1333 ms/frame).
    public void Validate()
    {
        int[] durations = [TypingInactivityMs, SpeedTypingActivationMs, SpeedTypingInactivityMs,
            IdleDecisionIntervalMs, RestingDecisionIntervalMs, SleepingTypingInactivityMs, CelebrationDurationMs];
        if (durations.Any(value => value <= 0) || CelebrationDurationMs > 2000 || SleepingTypingWakeWords <= 0)
            throw new ArgumentException("Animation durations and word thresholds must be positive; celebration must not exceed two seconds.");
        if (!double.IsFinite(IdleFramesPerSecond) || IdleFramesPerSecond is < 1 or > 60 ||
            !double.IsFinite(CelebrationFramesPerSecond) || CelebrationFramesPerSecond is < 1 or > 60 ||
            SleepingFrameDurationMs is < 16 or > 60000 || RestingFrameDurationMs is < 16 or > 60000)
            throw new ArgumentException("Invalid animation playback speed.");
        int[] probabilities = [IdleRemainPercent, IdleRestPercent, IdleSleepPercent, RestingRemainPercent, RestingIdlePercent];
        if (probabilities.Any(value => value is < 0 or > 100) ||
            IdleRemainPercent + IdleRestPercent + IdleSleepPercent != 100 || RestingRemainPercent + RestingIdlePercent != 100)
            throw new ArgumentException("Each state's random probabilities must be between 0 and 100 and total 100.");
    }
    public static bool IsKeypressDriven(CharacterState state) =>
        state is CharacterState.Typing or CharacterState.SpeedTyping or CharacterState.SleepingTyping;
}

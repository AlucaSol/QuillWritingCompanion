namespace TyperMan.Core;

// All calls are serialized by the WPF dispatcher adapter. Only anonymous transient
// timing/counters are held here; this class has no gameplay or persistence access.
public sealed class CharacterAnimationStateMachine : IDisposable
{
    private readonly Func<double> _nowMs;
    private readonly Func<int> _randomPercent;
    private bool _tracking, _disposed;
    private double _enteredAt, _lastActivityAt;
    private int _sleepingWords;
    private CharacterState _previousState;
    public CharacterAnimationConfig Config { get; }
    public CharacterState State { get; private set; } = CharacterState.Sleeping;
    public double? NextDeadlineMs { get; private set; }
    public event Action? Changed;
    public event Action? ScheduleChanged;
    public event Action? WritingPulse;
    public CharacterAnimationStateMachine(Func<double> nowMs, Func<int>? randomPercent = null, CharacterAnimationConfig? config = null)
    {
        Config = config ?? CharacterAnimationConfig.Default; Config.Validate();
        _nowMs = nowMs; _randomPercent = randomPercent ?? (() => Random.Shared.Next(100));
    }
    public void Track(bool enabled)
    {
        if (_disposed) return;
        _tracking = enabled;
        if (State == CharacterState.Celebration) return;
        Enter(enabled ? CharacterState.Idle : CharacterState.Sleeping);
    }
    public void Type()
    {
        if (_disposed || !_tracking) return;
        double now = _nowMs();
        // Activity at the exact boundary wins over a pending inactivity callback.
        // A genuinely longer gap must not extend the old continuous typing period.
        if (State == CharacterState.Celebration || (CharacterAnimationConfig.IsKeypressDriven(State) &&
            now - _lastActivityAt > InactivityMs(State))) ProcessTime();
        if (State == CharacterState.Celebration) return;
        if (State is CharacterState.Idle or CharacterState.Resting) Enter(CharacterState.Typing);
        else if (State == CharacterState.Sleeping) Enter(CharacterState.SleepingTyping);
        _lastActivityAt = now;
        if (State == CharacterState.Typing && now - _enteredAt >= Config.SpeedTypingActivationMs)
            Enter(CharacterState.SpeedTyping);
        ScheduleForState();
        WritingPulse?.Invoke();
    }
    public void WordCompleted()
    {
        if (_disposed || !_tracking) return;
        ProcessTime();
        if (State != CharacterState.SleepingTyping) return;
        if (++_sleepingWords >= Config.SleepingTypingWakeWords) Enter(CharacterState.Typing);
    }
    public bool Celebrate()
    {
        if (_disposed || !_tracking || State == CharacterState.Celebration) return false;
        _previousState = State;
        Enter(CharacterState.Celebration);
        return true;
    }
    public void TriggerDeveloperState(CharacterState state)
    {
        if (_disposed || State == CharacterState.Celebration) return;
        if (state is not (CharacterState.Idle or CharacterState.Sleeping or CharacterState.Resting))
            throw new ArgumentOutOfRangeException(nameof(state));
        // One entry, not an override: use exactly the same reset/scheduling path as gameplay.
        // Re-entry deliberately resets timers and frames even when the state is unchanged.
        Enter(_tracking ? state : CharacterState.Sleeping);
    }
    public void ProcessTime()
    {
        if (_disposed || NextDeadlineMs is not { } due || _nowMs() < due) return;
        switch (State)
        {
            case CharacterState.Celebration:
                Enter(!_tracking ? CharacterState.Sleeping : _previousState);
                break;
            case CharacterState.Typing:
                // Check the current activity reference, never a captured/stale timer timestamp.
                if (_nowMs() - _lastActivityAt >= Config.TypingInactivityMs) Enter(CharacterState.Idle);
                else if (_nowMs() - _enteredAt >= Config.SpeedTypingActivationMs) Enter(CharacterState.SpeedTyping);
                else ScheduleForState();
                break;
            case CharacterState.SpeedTyping: Enter(CharacterState.Typing); break;
            case CharacterState.SleepingTyping: Enter(CharacterState.Sleeping); break;
            case CharacterState.Idle:
                int idleRoll = Roll();
                var idleNext = idleRoll < Config.IdleRemainPercent ? CharacterState.Idle :
                    idleRoll < Config.IdleRemainPercent + Config.IdleRestPercent ? CharacterState.Resting : CharacterState.Sleeping;
                Decide(idleNext, Config.IdleDecisionIntervalMs); break;
            case CharacterState.Resting:
                Decide(Roll() < Config.RestingRemainPercent ? CharacterState.Resting : CharacterState.Idle, Config.RestingDecisionIntervalMs); break;
        }
    }
    private int Roll()
    {
        int value = _randomPercent();
        if (value is < 0 or >= 100) throw new InvalidOperationException("Random provider must return 0 through 99.");
        return value;
    }
    private void Decide(CharacterState next, int interval)
    {
        if (State != next) Enter(next);
        else SetDeadline(_nowMs() + interval); // No sprite restart on a same-state random result.
    }
    private int InactivityMs(CharacterState state) => state switch
    {
        CharacterState.SpeedTyping => Config.SpeedTypingInactivityMs,
        CharacterState.SleepingTyping => Config.SleepingTypingInactivityMs,
        _ => Config.TypingInactivityMs
    };
    private void Enter(CharacterState state)
    {
        NextDeadlineMs = null;
        _enteredAt = _lastActivityAt = _nowMs(); _sleepingWords = 0;
        State = state;
        ScheduleForState();
        Changed?.Invoke();
    }
    private void ScheduleForState()
    {
        double? due = State == CharacterState.Celebration ? _enteredAt + Config.CelebrationDurationMs :
            !_tracking ? null : State switch
            {
                CharacterState.Idle => _enteredAt + Config.IdleDecisionIntervalMs,
                CharacterState.Resting => _enteredAt + Config.RestingDecisionIntervalMs,
                CharacterState.Typing => Math.Min(_lastActivityAt + Config.TypingInactivityMs, _enteredAt + Config.SpeedTypingActivationMs),
                CharacterState.SpeedTyping => _lastActivityAt + Config.SpeedTypingInactivityMs,
                CharacterState.SleepingTyping => _lastActivityAt + Config.SleepingTypingInactivityMs,
                _ => null
            };
        SetDeadline(due);
    }
    private void SetDeadline(double? deadline) { NextDeadlineMs = deadline; ScheduleChanged?.Invoke(); }
    public void Dispose() { if (_disposed) return; _disposed = true; SetDeadline(null); }
}

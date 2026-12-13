using System.Diagnostics;
using System.Windows.Threading;
using TyperMan.Core;
namespace TyperMan.Services;

// WPF adapter: exactly one one-shot transition timer; no polling or frame-loop logic.
public sealed class CharacterStateController : IDisposable
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly CharacterAnimationStateMachine _machine;
    public CharacterState State => _machine.State;
    public CharacterAnimationConfig Config => _machine.Config;
    public event Action? Changed;
    public event Action? WritingPulse;
    public CharacterStateController()
    {
        _machine = new(() => _clock.Elapsed.TotalMilliseconds);
        _machine.Changed += () => Changed?.Invoke();
        _machine.WritingPulse += () => WritingPulse?.Invoke();
        _machine.ScheduleChanged += Schedule;
        _timer.Tick += OnDeadline;
    }
    private void Schedule()
    {
        _timer.Stop();
        if (_machine.NextDeadlineMs is not { } deadline) return;
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, deadline - _clock.Elapsed.TotalMilliseconds));
        _timer.Start();
    }
    private void OnDeadline(object? sender, EventArgs e)
    {
        _timer.Stop(); _machine.ProcessTime(); Schedule();
    }
    public void Track(bool enabled) { _dispatcher.VerifyAccess(); _machine.Track(enabled); }
    public void Type() { _dispatcher.VerifyAccess(); _machine.Type(); }
    public void WordCompleted() { _dispatcher.VerifyAccess(); _machine.WordCompleted(); }
    public bool Celebrate() { _dispatcher.VerifyAccess(); return _machine.Celebrate(); }
    // Temporary developer entry point; ordinary state management continues immediately.
    public void TriggerDeveloperState(CharacterState state) { _dispatcher.VerifyAccess(); _machine.TriggerDeveloperState(state); }
    public void Dispose()
    {
        _dispatcher.VerifyAccess(); _machine.Dispose(); _timer.Stop();
        _timer.Tick -= OnDeadline; _machine.ScheduleChanged -= Schedule; _clock.Stop();
    }
}

using System.Windows.Media;
using System.Windows.Threading;
namespace TyperMan.Animation;

public sealed class SpritePlayer : IDisposable
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private PlaybackCursor? _cursor;
    private IReadOnlyList<ImageSource> _frames = [];
    private bool _inputDriven;
    public ImageSource? CurrentFrame { get; private set; }
    public bool IsRunning => _timer.IsEnabled;
    public event Action? FrameChanged;
    public SpritePlayer() => _timer.Tick += Tick;
    public void Play(AnimationClip clip, IReadOnlyList<ImageSource> frames, bool inputDriven = false)
    {
        Stop();
        if (frames.Count != clip.Frames.Count) throw new ArgumentException("Decoded frame count differs from manifest.");
        _frames = frames; _inputDriven = inputDriven;
        _cursor = new PlaybackCursor(clip);
        Present();
        if (!inputDriven && _cursor.IsRunning) _timer.Start();
    }
    // Receives an anonymous writing pulse, never a key identity or text.
    public void AdvanceOnInput()
    {
        if (_inputDriven && _cursor is not null && _cursor.Advance()) Present();
    }
    private void Tick(object? sender, EventArgs e)
    {
        if (_cursor is null) { Stop(); return; }
        if (_cursor.Advance()) Present();
        if (!_cursor.IsRunning) _timer.Stop();
    }
    private void Present()
    {
        CurrentFrame = _frames[_cursor!.FrameIndex];
        _timer.Interval = TimeSpan.FromMilliseconds(_cursor.DurationMs);
        FrameChanged?.Invoke();
    }
    public void Stop() { _timer.Stop(); _cursor = null; _frames = []; _inputDriven = false; }
    public void Dispose() { Stop(); _timer.Tick -= Tick; CurrentFrame = null; }
}

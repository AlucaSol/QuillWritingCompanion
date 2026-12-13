namespace TyperMan.Animation;

// Both the runtime and development preview use this sequence and termination policy.
public sealed class PlaybackCursor
{
    private readonly AnimationClip _clip;
    private readonly int[] _sequence;
    private int _position;
    public int FrameIndex => _sequence[_position];
    public int DurationMs => _clip.Frames[FrameIndex].DurationMs;
    public bool IsRunning { get; private set; }
    public PlaybackCursor(AnimationClip clip)
    {
        clip.Validate(); _clip = clip;
        var order = Enumerable.Range(0, clip.Frames.Count).ToList();
        if (clip.LoopMode == AnimationLoopMode.PingPong && order.Count > 2)
            order.AddRange(Enumerable.Range(1, order.Count - 2).Reverse());
        _sequence = order.ToArray(); IsRunning = clip.Frames.Count > 1;
    }
    public bool Advance()
    {
        if (!IsRunning) return false;
        if (_position + 1 < _sequence.Length) { _position++; return true; }
        if (_clip.LoopMode is AnimationLoopMode.Loop or AnimationLoopMode.PingPong) { _position = 0; return true; }
        IsRunning = false;
        // Once returns to the initial pose; HoldLastFrame retains the final pose.
        if (_clip.LoopMode == AnimationLoopMode.Once) { _position = 0; return true; }
        return false;
    }
}

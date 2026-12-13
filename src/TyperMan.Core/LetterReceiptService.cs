namespace TyperMan.Core;

// Future letter producers deliver their stable letter ID here exactly as received.
// No delivery timers, generated letters, or inbox lifecycle are introduced.
public sealed class LetterReceiptService(GameplayState state) : IDisposable
{
    private bool _disposed;
    public event Action? Received;
    public bool Receive(Guid letterId, bool notify = true)
    {
        if(_disposed)return false;
        if(letterId==Guid.Empty)throw new ArgumentException("A stable non-empty letter ID is required.",nameof(letterId));
        if(state.ReceivedLetterIds.Contains(letterId))return false;
        long total=checked(state.LifetimeLettersReceived+1);
        state.ReceivedLetterIds.Add(letterId);
        state.LifetimeLettersReceived=total;
        if(notify)Received?.Invoke();
        return true;
    }
    public void Dispose() { _disposed=true;Received=null; }
}

namespace TyperMan.Core;

// No key identities, text, timestamps, or input sequences enter this class.
public sealed class WordCountingService
{
    private int _pendingInputs;
    public event Action? TypingActivity;
    public event Action? WordCounted;

    public void Process(InputCategory category)
    {
        switch (category)
        {
            case InputCategory.WritingInput:
                if (_pendingInputs < int.MaxValue) _pendingInputs++;
                TypingActivity?.Invoke();
                break;
            case InputCategory.Space:
                var hasWord = _pendingInputs > 0;
                _pendingInputs = 0;
                if (hasWord) WordCounted?.Invoke();
                break;
            case InputCategory.Backspace:
                if (_pendingInputs > 0) _pendingInputs--;
                break;
        }
    }

    public void ClearPending() => _pendingInputs = 0;
}

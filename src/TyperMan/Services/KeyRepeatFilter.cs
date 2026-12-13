namespace TyperMan.Services;

// A short-lived input gate, not a typing history. Key identities remain only while
// their physical key is held so Windows auto-repeat cannot publish duplicate events.
internal sealed class KeyRepeatFilter
{
    private readonly HashSet<ushort> _held = [];

    public bool Press(ushort virtualKey) => _held.Add(virtualKey);

    public void Release(ushort virtualKey) => _held.Remove(virtualKey);

    public void Clear() => _held.Clear();
}

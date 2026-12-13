using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using TyperMan.Core;
using TyperMan.Interop;

namespace TyperMan.Services;

public sealed class KeyboardActivityService : IDisposable
{
    private readonly HwndSource _source;
    private readonly KeyRepeatFilter _repeatFilter = new();
    private bool _registered;
    private bool _disposed;
    public bool IsRunning => _registered;
    public event Action<InputCategory>? Activity;

    public KeyboardActivityService(HwndSource source)
    {
        _source = source;
        _source.AddHook(WindowProc);
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_registered) return;
        _repeatFilter.Clear();
        var device = new RawInputInterop.Device { UsagePage = 1, Usage = 6, Flags = RawInputInterop.RidevInputSink, Target = _source.Handle };
        if (!RawInputInterop.RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf<RawInputInterop.Device>()))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        _registered = true;
    }

    public void Stop()
    {
        if (!_registered) return;
        // Immediately stop publishing even if Windows reports a removal failure.
        _registered = false;
        _repeatFilter.Clear();
        var device = new RawInputInterop.Device { UsagePage = 1, Usage = 6, Flags = RawInputInterop.RidevRemove, Target = 0 };
        if (!RawInputInterop.RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf<RawInputInterop.Device>()))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private unsafe nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != RawInputInterop.WmInput || !_registered) return 0;
        NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out uint foregroundProcess);
        if (foregroundProcess == Environment.ProcessId) return 0;
        // Stack-only packet. No retained key identities, scan codes, device IDs or timestamps.
        byte* packet = stackalloc byte[64];
        uint size = 64;
        uint headerSize = (uint)sizeof(RawInputInterop.Header);
        uint read = RawInputInterop.GetRawInputData(lParam, RawInputInterop.RidInput, packet, ref size, headerSize);
        if (read != uint.MaxValue && read >= headerSize + sizeof(RawInputInterop.Keyboard))
        {
            var header = (RawInputInterop.Header*)packet;
            if (header->Type == 1)
            {
                var key = (RawInputInterop.Keyboard*)(packet + headerSize);
                ushort virtualKey = key->VKey;
                bool isRelease = (key->Flags & 1) != 0;
                if (isRelease)
                {
                    _repeatFilter.Release(virtualKey);
                    return 0;
                }
                if (!_repeatFilter.Press(virtualKey)) return 0;
                bool shortcut = IsDown(0x11) || IsDown(0x12) || IsDown(0x5B) || IsDown(0x5C);
                var category = Classify(virtualKey, false, shortcut);
                if (category != InputCategory.IgnoredInput) Activity?.Invoke(category);
            }
        }
        // Leave unhandled so HwndSource/DefWindowProc performs WM_INPUT cleanup.
        return 0;
    }

    private static bool IsDown(int key) => (NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0;

    // Transient classification boundary; these values must never be logged or stored.
    internal static InputCategory Classify(ushort virtualKey, bool isRelease, bool shortcut)
    {
        if (isRelease || shortcut) return InputCategory.IgnoredInput;
        return virtualKey switch
        {
            0x20 => InputCategory.Space,
            0x08 => InputCategory.Backspace,
            0x2E => InputCategory.Delete,
            >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A or >= 0x60 and <= 0x69
                or 0x6A or 0x6B or 0x6D or 0x6E or 0x6F
                or >= 0xBA and <= 0xC0 or >= 0xDB and <= 0xDF or 0xE2 => InputCategory.WritingInput,
            _ => InputCategory.IgnoredInput
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        try { Stop(); }
        finally { _source.RemoveHook(WindowProc); _disposed = true; }
    }
}

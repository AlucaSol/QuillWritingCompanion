using System.Runtime.InteropServices;

namespace TyperMan.Interop;

internal static class RawInputInterop
{
    internal const int WmInput = 0x00FF;
    internal const uint RidInput = 0x10000003, RidevInputSink = 0x100, RidevRemove = 1;
    [StructLayout(LayoutKind.Sequential)]
    internal struct Device { public ushort UsagePage, Usage; public uint Flags; public nint Target; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Header { public uint Type, Size; public nint Device, WParam; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Keyboard { public ushort MakeCode, Flags, Reserved, VKey; public uint Message, ExtraInformation; }
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterRawInputDevices(ref Device device, uint count, uint size);
    [DllImport("user32.dll", SetLastError = true)]
    internal static extern unsafe uint GetRawInputData(nint input, uint command, void* data, ref uint size, uint headerSize);
}

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TyperMan.Core;
using TyperMan.Interop;
using TyperMan.Views;

namespace TyperMan.Services;

public sealed class WindowManagementService : IDisposable
{
    private readonly MainWindow _main;
    private readonly SettingsWindow _settings;
    private readonly AppSettings _state;
    private readonly Action _changed;
    private readonly nint _mainHandle, _settingsHandle;
    private readonly HwndSource _mainSource, _settingsSource;
    private readonly TyperMan.ViewModels.MainViewModel? _model;
    private bool _syncing, _disposed;

    public WindowManagementService(MainWindow main, SettingsWindow settings, AppSettings state, Action changed)
    {
        _model=main.DataContext as TyperMan.ViewModels.MainViewModel;
        if(_model is not null)_model.PropertyChanged+=SceneChanged;
        _main = main; _settings = settings; _state = state; _changed = changed;
        _mainHandle = new WindowInteropHelper(main).EnsureHandle();
        settings.Owner = main;
        _settingsHandle = new WindowInteropHelper(settings).EnsureHandle();
        _mainSource = HwndSource.FromHwnd(_mainHandle);
        _settingsSource = HwndSource.FromHwnd(_settingsHandle);
        _mainSource.AddHook(WindowProc);
        _settingsSource.AddHook(WindowProc);
        ConfigureNoActivate(_mainHandle);
        ConfigureNoActivate(_settingsHandle);
        main.LocationChanged += PositionChanged;
        main.SizeChanged += SizeChanged;
        main.IsVisibleChanged += VisibilityChanged;
        main.StateChanged += StateChanged;
        ApplySettings();
    }

    internal static void ConfigureNoActivate(nint handle)
    {
        NativeMethods.SetExtendedStyle(handle, NativeMethods.GetExtendedStyle(handle) | NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow);
    }

    public void RestorePosition()
    {
        NativeMethods.GetWindowRect(_mainHandle, out var rect);
        var work = NativeMethods.WorkArea(_mainHandle);
        int x = _state.WindowLeft ?? work.Right - rect.Width - 24;
        int y = _state.WindowTop ?? work.Bottom - rect.Height - 24;
        NativeMethods.SetWindowPos(_mainHandle, 0, x, y, 0, 0, NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate | NativeMethods.SwpNoZOrder);
        ClampToDesktop();
        Synchronize();
    }

    public void ApplySettings()
    {
        long style = NativeMethods.GetExtendedStyle(_mainHandle) | NativeMethods.WsExLayered | NativeMethods.WsExNoActivate;
        if (_state.IsPinned) style |= NativeMethods.WsExTransparent;
        else style &= ~NativeMethods.WsExTransparent;
        NativeMethods.SetExtendedStyle(_mainHandle, style);
        _main.Topmost = _settings.Topmost = _state.AlwaysOnTop;
        SetStacking(_mainHandle);
        SetStacking(_settingsHandle);
    }

    private void SetStacking(nint handle) => NativeMethods.SetWindowPos(handle,
        _state.AlwaysOnTop ? NativeMethods.HwndTopmost : NativeMethods.HwndNotTopmost,
        0, 0, 0, 0, NativeMethods.SwpNoActivate | NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoOwnerZOrder);

    public void ClampToDesktop()
    {
        if (_disposed) return;
        NativeMethods.GetWindowRect(_mainHandle, out var rect);
        var monitor = NativeMethods.MonitorFromRect(ref rect, 2);
        var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        if (!NativeMethods.GetMonitorInfo(monitor, ref info)) return;
        int x = Math.Clamp(rect.Left, info.Work.Left, Math.Max(info.Work.Left, info.Work.Right - rect.Width));
        int y = Math.Clamp(rect.Top, info.Work.Top, Math.Max(info.Work.Top, info.Work.Bottom - rect.Height));
        NativeMethods.SetWindowPos(_mainHandle, 0, x, y, 0, 0, NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);
        Synchronize();
    }

    private void Synchronize()
    {
        if (_syncing || _disposed) return;
        _syncing = true;
        try
        {
            NativeMethods.GetWindowRect(_mainHandle, out var rect);
            double scale = NativeMethods.GetDpiForWindow(_mainHandle) / 96d;
            int size = (int)Math.Round(WidgetDimensions.CogSize * scale);
            int margin = (int)Math.Round(WidgetDimensions.CogMargin * scale);
            NativeMethods.SetWindowPos(_settingsHandle, 0, rect.Right - (int)Math.Round(NavigationLayout.Width(_model)*scale) - margin, rect.Top + (int)Math.Round(NavigationLayout.Top(_model,rect.Height/scale)*scale), (int)Math.Round(NavigationLayout.Width(_model)*scale), (int)Math.Round(NavigationLayout.Height*scale),
                NativeMethods.SwpNoActivate | NativeMethods.SwpNoZOrder | NativeMethods.SwpNoOwnerZOrder);
            if (_state.WindowLeft != rect.Left || _state.WindowTop != rect.Top)
            {
                _state.WindowLeft = rect.Left; _state.WindowTop = rect.Top; _changed();
            }
        }
        finally { _syncing = false; }
    }

    private nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeMethods.WmMouseActivate) { handled = true; return 3; /* MA_NOACTIVATE */ }
        if (message == NativeMethods.WmDpiChanged || (hwnd == _mainHandle && message is NativeMethods.WmDisplayChange or NativeMethods.WmSettingChange))
            _main.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { if (!_disposed) { _settings.CloseMenu(); ClampToDesktop(); } }));
        return 0;
    }
    private void SceneChanged(object? sender,System.ComponentModel.PropertyChangedEventArgs e) { if(e.PropertyName=="IsHome"){_settings.CloseMenu();Synchronize();} }
    private void PositionChanged(object? sender, EventArgs e) { _settings.CloseMenu(); Synchronize(); }
    private void SizeChanged(object sender, SizeChangedEventArgs e) => Synchronize();
    private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_main.IsVisible) { _settings.Show(); Synchronize(); }
        else { _settings.CloseMenu(); _settings.Hide(); }
    }
    private void StateChanged(object? sender, EventArgs e)
    {
        if (_main.WindowState == WindowState.Minimized) { _settings.CloseMenu(); _settings.Hide(); }
        else if (_main.IsVisible) { _settings.Show(); Synchronize(); }
    }
    public void Dispose()
    {
        _disposed = true;
        if(_model is not null)_model.PropertyChanged-=SceneChanged;
        _main.LocationChanged -= PositionChanged; _main.SizeChanged -= SizeChanged;
        _main.IsVisibleChanged -= VisibilityChanged; _main.StateChanged -= StateChanged;
        _mainSource.RemoveHook(WindowProc); _settingsSource.RemoveHook(WindowProc);
    }
}

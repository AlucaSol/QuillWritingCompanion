using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using TyperMan.Core;
using TyperMan.Services;
using TyperMan.ViewModels;
using TyperMan.Views;

namespace TyperMan;

public partial class App : Application
{
    private Mutex? _instance;
    private bool _ownsMutex;
    private MainViewModel? _model;
    private KeyboardActivityService? _keyboard;
    private WindowManagementService? _windows;
    private SettingsWindow? _settings;
    private bool _noticeOpen;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = new Mutex(true, "Local\\TyperMan-" + Environment.UserName, out _ownsMutex);
        if (!_ownsMutex) { Shutdown(); return; }
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TyperMan");
        _model = new MainViewModel(new PersistenceService(directory));
        var main = new MainWindow { DataContext = _model };
        MainWindow = main;
        _settings = new SettingsWindow { DataContext = _model };
        _windows = new WindowManagementService(main, _settings, _model.Settings, _model.MarkDirty);
        _model.WindowSettingsChanged += _windows.ApplySettings;
        _model.MenuCloseRequested += _settings.CloseMenu;
        _model.ConsentRequested += ShowNotice;
        _model.NewBookRequested += ShowNewBook;
        _model.ResetRequested += ResetData;
        _keyboard = new KeyboardActivityService(HwndSource.FromHwnd(new WindowInteropHelper(main).Handle));
        _model.AttachKeyboard(_keyboard);
        _windows.RestorePosition();
        main.Show();
        _windows.ClampToDesktop();
        _model.MarkDirty();
        _model.Flush();
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_model.Settings.HasAcceptedTrackingNotice) ShowNotice();
            if (!_model.Game.HasCompletedFirstLaunch) { ShowNewBook(); _model.CompleteFirstLaunch(); }
        }));
    }

    private void ShowNotice()
    {
        if (_model is null || _noticeOpen) return;
        _noticeOpen = true;
        _model.SetDialogOpen(true);
        _settings?.CloseMenu();
        try
        {
            var notice = new PrivacyWindow { Owner = MainWindow, Topmost = _model.AlwaysOnTop };
            bool? result = notice.ShowDialog();
            if (result == true) _model.AcceptNotice(notice.EnableTracking);
        }
        finally { _noticeOpen = false; _model.SetDialogOpen(false); }
    }

    private void ShowNewBook()
    {
        if (_model is null || _noticeOpen || _model.HasActiveManuscript) return;
        _noticeOpen = true; _settings?.CloseMenu(); _model.SetDialogOpen(true);
        try
        {
            var window = new NewManuscriptWindow { Owner = MainWindow, Topmost = _model.AlwaysOnTop };
            if (window.ShowDialog() == true) _model.CreateBook(window.Model.Title, window.Model.Genre);
        }
        finally { _noticeOpen = false; _model.SetDialogOpen(false); }
    }
    private void ResetData()
    {
        if (_model is null || _noticeOpen) return;
        _model.SetDialogOpen(true);
        try
        {
            if (new ResetWindow { Owner = MainWindow, Topmost = _model.AlwaysOnTop }.ShowDialog() != true) return;
            try { _model.FactoryReset(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                MessageBox.Show(MainWindow, "The reset could not be completed. Some data may remain. TyperMan will exit without saving.\n\n" + ex.Message, "Reset failed");
            }
            Shutdown();
        }
        finally { _model.SetDialogOpen(false); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _keyboard?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { /* Receiver is being destroyed; registration cannot outlive the process. */ }
        _windows?.Dispose();
        _model?.Dispose();
        if (_ownsMutex) _instance?.ReleaseMutex();
        _instance?.Dispose();
        base.OnExit(e);
    }
}

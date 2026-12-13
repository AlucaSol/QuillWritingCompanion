using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using TyperMan.Interop;
using TyperMan.Services;
using TyperMan.ViewModels;

namespace TyperMan.Views;

public partial class SettingsWindow : Window
{
    private HwndSource? _popupSource;
    public SettingsWindow()
    {
        InitializeComponent();
        SettingsPopup.CustomPopupPlacementCallback = PlaceMenu;
    }
    public void CloseMenu() => SettingsPopup.IsOpen = false;
    private void CogPressed(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel model && model.Game.PendingNewManuscriptPrompt && !model.HasActiveManuscript)
        {
            e.Handled = true;
            Dispatcher.BeginInvoke(new Action(() => model.HandleCog()));
        }
    }
    private CustomPopupPlacement[] PlaceMenu(Size popup, Size target, Point offset)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var work = NativeMethods.WorkArea(handle);
        var origin = Cog.PointToScreen(new Point());
        var scale = NativeMethods.GetDpiForWindow(handle) / 96d;
        double minX = (work.Left - origin.X) / scale, maxX = (work.Right - origin.X) / scale - popup.Width;
        double minY = (work.Top - origin.Y) / scale, maxY = (work.Bottom - origin.Y) / scale - popup.Height;
        double x = Math.Clamp(target.Width - popup.Width, minX, Math.Max(minX, maxX));
        if(Owner is { } owner)
        {
            var corner=owner.PointToScreen(new Point());
            minX=Math.Max(minX,(corner.X-origin.X)/scale);maxX=Math.Min(maxX,(corner.X-origin.X)/scale+owner.ActualWidth-popup.Width);
            minY=Math.Max(minY,(corner.Y-origin.Y)/scale);maxY=Math.Min(maxY,(corner.Y-origin.Y)/scale+owner.ActualHeight-popup.Height);
            x=Math.Clamp(target.Width-popup.Width,minX,Math.Max(minX,maxX));
        }
        double y = DataContext is MainViewModel {IsLetters:true}?target.Height+4:-popup.Height-4;
        if (y > maxY) y = -popup.Height - 4;
        y = Math.Clamp(y, minY, Math.Max(minY, maxY));
        return [new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.None)];
    }
    private void MenuOpened(object sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var work = NativeMethods.WorkArea(handle);
        var scale = NativeMethods.GetDpiForWindow(handle) / 96d;
        var model=DataContext as MainViewModel;
        double sceneHeight=Owner?.ActualHeight??WidgetDimensions.Height;
        double top=NavigationLayout.Top(model,sceneHeight);
        double available=model?.IsLetters==true?sceneHeight-top-NavigationLayout.Height-12:top-12;
        MenuScroll.MaxHeight = Math.Max(40,Math.Min(available,work.Height/scale-24));
        _popupSource = PresentationSource.FromVisual(MenuSurface) as HwndSource;
        if (_popupSource is null) return;
        WindowManagementService.ConfigureNoActivate(_popupSource.Handle);
        _popupSource.AddHook(PopupProc);
        ApplyPopupStacking();
        if (DataContext is MainViewModel currentModel) currentModel.WindowSettingsChanged += ApplyPopupStacking;
    }
    private void ApplyPopupStacking()
    {
        if (_popupSource is null) return;
        bool topmost = DataContext is MainViewModel { AlwaysOnTop: true };
        NativeMethods.SetWindowPos(_popupSource.Handle, topmost ? NativeMethods.HwndTopmost : NativeMethods.HwndNotTopmost,
            0, 0, 0, 0, NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate | NativeMethods.SwpNoOwnerZOrder);
    }
    private void MenuClosed(object sender, EventArgs e)
    {
        if (DataContext is MainViewModel model) model.WindowSettingsChanged -= ApplyPopupStacking;
        _popupSource?.RemoveHook(PopupProc); _popupSource = null;
    }
    private static nint PopupProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeMethods.WmMouseActivate) { handled = true; return 3; }
        return 0;
    }
}

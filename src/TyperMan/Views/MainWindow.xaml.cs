using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using TyperMan.ViewModels;

namespace TyperMan.Views;

public partial class MainWindow : Window
{
    private readonly TyperMan.Core.ClickGesture _click=new(SystemParameters.MinimumHorizontalDragDistance,SystemParameters.MinimumVerticalDragDistance);
    private HomeView? _clickHome;
    public MainWindow() => InitializeComponent();
    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not MainViewModel { IsPinned: false }) return;
        if (IsInsideInteractiveContent(e.OriginalSource as DependencyObject)) return;
        var home=((System.Windows.Controls.Grid)Content).Children.OfType<HomeView>().FirstOrDefault(v=>v.IsVisible);
        if(home is not null && home.IsQuillAt(e.GetPosition(home)))
        {
            var point=e.GetPosition(this);_click.Begin(point.X,point.Y);_clickHome=home;CaptureMouse();e.Handled=true;return;
        }
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); }
            catch (InvalidOperationException) { /* Button released before native move loop began. */ }
            e.Handled = true;
        }
    }
    private void OnDragMove(object sender,MouseEventArgs e)
    {
        if(!_click.Pending)return;
        if(DataContext is not MainViewModel {IsPinned:false} || e.LeftButton!=MouseButtonState.Pressed){_click.Cancel();ReleaseMouseCapture();return;}
        var point=e.GetPosition(this);
        if(!_click.Move(point.X,point.Y))return;
        _click.Cancel();_clickHome=null;ReleaseMouseCapture();
        try{DragMove();}catch(InvalidOperationException){}
        e.Handled=true;
    }
    private void OnClickEnd(object sender,MouseButtonEventArgs e)
    {
        if(!_click.Pending)return;var home=_clickHome;var point=e.GetPosition(this);
        bool clicked=_click.End(point.X,point.Y);_clickHome=null;ReleaseMouseCapture();
        if(clicked && home is not null && home.IsQuillAt(e.GetPosition(home)))home.QuillClicked();
        e.Handled=true;
    }
    private void OnCaptureLost(object sender,MouseEventArgs e){_click.Cancel();_clickHome=null;}
    private static bool IsInsideInteractiveContent(DependencyObject? node)
    {
        while (node is not null)
        {
            // RichTextBox hyperlinks must receive the original left-click. The window's
            // drag handler runs first because it is registered as a preview/tunnelling
            // handler, so treating document content as a drag target prevents navigation.
            if (node is ButtonBase or ScrollViewer or TextBoxBase or Hyperlink) return true;
            node = node switch
            {
                FrameworkContentElement content => content.Parent ?? ContentOperations.GetParent(content),
                Visual visual => VisualTreeHelper.GetParent(visual),
                _ => null
            };
        }
        return false;
    }
    protected override void OnClosed(EventArgs e) { base.OnClosed(e); Application.Current.Shutdown(); }
}

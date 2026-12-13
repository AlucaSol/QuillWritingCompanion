using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
namespace TyperMan.Views;
public partial class AchievementsView : UserControl
{
    private static BitmapSource? _background;
    public AchievementsView()
    {
        InitializeComponent();
        IsVisibleChanged+=(_,_)=> { if(IsVisible)LoadBackground(); };
    }
    private void LoadBackground()
    {
        if(_background is null)
        {
            using var stream=Application.GetResourceStream(new Uri("pack://application:,,,/TyperMan;component/Assets/Achievements/background.png"))!.Stream;
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();_background=bitmap;
        }
        Book.Source=_background;
    }
}

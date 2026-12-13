using System.Windows;

namespace TyperMan.Views;
public partial class PrivacyWindow : Window
{
    public bool EnableTracking { get; private set; }
    public PrivacyWindow() => InitializeComponent();
    private void StayPaused(object sender, RoutedEventArgs e) { EnableTracking = false; DialogResult = true; }
    private void Enable(object sender, RoutedEventArgs e) { EnableTracking = true; DialogResult = true; }
}

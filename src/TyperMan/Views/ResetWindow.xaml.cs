using System.Windows;
namespace TyperMan.Views;
public partial class ResetWindow : Window
{
    public ResetWindow() => InitializeComponent();
    private void Confirm(object sender, RoutedEventArgs e) => DialogResult = true;
}

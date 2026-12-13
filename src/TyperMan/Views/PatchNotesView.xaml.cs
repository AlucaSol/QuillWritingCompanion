using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

namespace TyperMan.Views;

public partial class PatchNotesView : UserControl
{
    public PatchNotesView() => InitializeComponent();

    private void Hyperlink_RequestNavigate(
        object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.ToString(),
                "Unable to open website",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
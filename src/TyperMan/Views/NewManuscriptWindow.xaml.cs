using System.Windows;
using System.Windows.Controls;
using TyperMan.Core;
using TyperMan.ViewModels;
namespace TyperMan.Views;
public partial class NewManuscriptWindow : Window
{
    public NewManuscriptViewModel Model { get; } = new();
    public NewManuscriptWindow()
    {
        InitializeComponent(); DataContext = Model;
        foreach (BookGenre genre in Enum.GetValues<BookGenre>())
        {
            var button = new RadioButton { Content = GameplayConfig.DisplayName(genre), GroupName = "Genre",
                Margin = new Thickness(0,0,10,8), Padding = new Thickness(5), IsChecked = genre == Model.Genre };
            button.Checked += (_, _) => Model.Genre = genre;
            Genres.Children.Add(button);
        }
    }
    private void Randomize(object sender, RoutedEventArgs e) => Model.Randomize();
    private void Begin(object sender, RoutedEventArgs e) { if (Model.CanBegin) DialogResult = true; }
}

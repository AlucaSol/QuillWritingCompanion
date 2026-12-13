using System.ComponentModel;
using TyperMan.Core;
namespace TyperMan.ViewModels;
public sealed class NewManuscriptViewModel : INotifyPropertyChanged
{
    private string _title = BookTitleGenerator.Generate(BookGenre.Fantasy);
    private bool _suggestion = true;
    private BookGenre _genre;
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Title { get => _title; set { _title = value; _suggestion = false; Changed(nameof(Title)); Changed(nameof(CanBegin)); } }
    public BookGenre Genre
    {
        get => _genre;
        set { _genre = value; if (_suggestion) Randomize(); Changed(nameof(Genre)); Changed(nameof(TargetLabel)); }
    }
    public bool CanBegin => !string.IsNullOrWhiteSpace(Title);
    public string TargetLabel => $"Manuscript target: {GameplayConfig.Target(Genre):N0} words";
    public void Randomize() { _title = BookTitleGenerator.Generate(Genre); _suggestion = true; Changed(nameof(Title)); Changed(nameof(CanBegin)); }
    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

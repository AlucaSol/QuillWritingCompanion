using System.Windows;
using System.Windows.Controls;
using TyperMan.Core;
using TyperMan.Services;
using TyperMan.ViewModels;
namespace TyperMan.Views;
public partial class LettersView : UserControl
{
    private MainViewModel? _model;private Guid? _selected;
    public LettersView()
    {
        InitializeComponent();DataContextChanged+=(_,_)=>{if(_model is not null)_model.PropertyChanged-=Changed;_model=DataContext as MainViewModel;if(_model is not null)_model.PropertyChanged+=Changed;Refresh();};
        IsVisibleChanged+=(_,_)=>{if(IsVisible){InboxPanel.Visibility=Reader.Visibility=Visibility.Collapsed;_selected=null;_model?.Editorial.Check();Refresh();}};
    }
    private void Changed(object? sender,System.ComponentModel.PropertyChangedEventArgs e){if(e.PropertyName==nameof(MainViewModel.Inbox))Refresh();}
    private void Refresh()
    {
        if(_model is null || !IsVisible)return;
        MailboxImage.Source=LetterResources.Mailbox(_model.HasUnreadLetters);Subjects.ItemsSource=_model.Inbox.ToArray();Empty.Visibility=_model.Game.Inbox.Count==0?Visibility.Visible:Visibility.Collapsed;
        if(_selected is {} id && !_model.Game.Inbox.Any(l=>l.LetterId==id)){_selected=null;Reader.Visibility=Visibility.Collapsed;}
    }
    private void MailboxClick(object sender,RoutedEventArgs e){_model?.Editorial.Check();InboxPanel.Visibility=Visibility.Visible;Refresh();}
    private void OpenLetter(object sender,RoutedEventArgs e)
    {
        if(_model is null || ((Button)sender).DataContext is not Letter letter)return;
        if(!_model.Editorial.Open(letter.LetterId))return;
        _selected=letter.LetterId;Body.Text=letter.Body;Reader.Visibility=Visibility.Visible;Refresh();
    }
    private void CloseLetter(object sender,RoutedEventArgs e){_selected=null;Reader.Visibility=Visibility.Collapsed;}
}

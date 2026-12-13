using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TyperMan.Animation;
using TyperMan.Core;
using TyperMan.Services;
using TyperMan.ViewModels;
namespace TyperMan.Views;
public partial class LibraryView : UserControl
{
    private MainViewModel? _model;
    private GameplayState? _preview;
    private bool _showGuides;
    public LibraryLayoutConfig Layout { get; }=LibraryLayoutConfig.Default;
    public LibraryView()
    {
        InitializeComponent(); Layout.Validate();
        Scene.Width=Bookshelf.Width=Layout.ReferenceWidth;Scene.Height=Bookshelf.Height=Layout.ReferenceHeight;
        DataContextChanged+=(_,_)=>
        {
            if(_model is not null)_model.PropertyChanged-=Changed;
            _model=DataContext as MainViewModel;
            if(_model is not null)_model.PropertyChanged+=Changed;
            Refresh();
        };
        IsVisibleChanged+=(_,_)=> { if(IsVisible) Refresh(); };
        Loaded+=(_,_)=>Refresh();
    }
    private void Changed(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
    { if(e.PropertyName==nameof(MainViewModel.Library))Refresh(); }
    // Development-only display data: no model, progression, keyboard hook or persistence.
    public void SetPreview(GameplayState state,bool guides)
    { _preview=state;_showGuides=guides;Refresh(); }
    private void Refresh()
    {
        if(!IsVisible)return;
        var game=_preview??_model?.Game;if(game is null)return;
        var resources=LibraryResourceService.Shared;
        Bookshelf.Source=resources.Get(resources.Assets.Bookshelf);
        Contents.Children.Clear();Guides.Children.Clear();
        if(game.Active is { IsDemo:false } active)
            Add(active,resources.Assets.Manuscript,Layout.Manuscript(resources.Assets.Manuscript.Width,resources.Assets.Manuscript.Height),"ActiveManuscript");
        foreach(var (slot,book) in PublicationCatalog.Visible(game.Manuscripts,Layout.Capacity).OrderBy(p=>p.Key))
        {
            var asset=resources.BookFor(book);
            Add(book,asset,Layout.Book(slot,asset.Width,asset.Height),"BookSlot"+slot);
        }
        if(_showGuides)DrawGuides();
    }
    private void Add(Manuscript book,LibraryAsset asset,LibraryPlacement placement,string name)
    {
        var image=new Image { Name=name,Source=LibraryResourceService.Shared.Get(asset),Width=placement.Width,Height=placement.Height,
            Stretch=Stretch.Uniform,DataContext=book,ToolTip=new ToolTip {Content=book,ContentTemplate=(DataTemplate)Resources[book.Status==ManuscriptStatus.Published?"PublishedTooltip":"ManuscriptTooltip"]} };
        ToolTipService.SetInitialShowDelay(image,300);ToolTipService.SetShowDuration(image,12000);
        Canvas.SetLeft(image,placement.X);Canvas.SetTop(image,placement.Y);Contents.Children.Add(image);
    }
    private void DrawGuides()
    {
        void Box(double x,double y,double width,double height,string label,Brush brush)
        {
            var box=new Rectangle {Width=width,Height=height,Stroke=brush,StrokeThickness=3};Canvas.SetLeft(box,x);Canvas.SetTop(box,y);Guides.Children.Add(box);
            var text=new TextBlock {Text=label,FontSize=22,Foreground=brush,Background=Brushes.White};Canvas.SetLeft(text,x);Canvas.SetTop(text,y);Guides.Children.Add(text);
        }
        var region=Layout.ManuscriptRegion;Box(region.Left,region.Top,region.Width,region.Height,"Manuscript",Brushes.Teal);
        region=Layout.ReservedShelf;Box(region.Left,region.Top,region.Width,region.Height,"Reserved",Brushes.Teal);
        for(int slot=0;slot<Layout.Capacity;slot++)
        {
            var shelf=Layout.PublishedShelves[slot/Layout.BooksPerShelf];double width=shelf.Width/Layout.BooksPerShelf;
            Box(shelf.Left+slot%Layout.BooksPerShelf*width,shelf.Top,width,shelf.Height,(slot+1).ToString(),Brushes.OrangeRed);
            var limit=Layout.Book(slot,Layout.MaximumBookWidth,Layout.MaximumBookHeight);
            Box(limit.X,limit.Y,limit.Width,limit.Height,"",Brushes.Teal);
        }
    }
}

using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Core;
using TyperMan.Services;
using TyperMan.ViewModels;
using TyperMan.Views;
using TyperMan.ArtworkImporter;
using TyperMan.Animation;
namespace TyperMan.Tests;
internal static partial class Program
{
    private static GameplayState LibraryFixture(int count,bool active=false)
    {
        var state=new GameplayState();var date=new DateTimeOffset(2025,1,1,0,0,0,TimeSpan.Zero);
        for(int i=1;i<=count;i++)state.Manuscripts.Add(new(){Id=new Guid(i,0,0,new byte[8]),Title=$"Published book {i}",Genre="Fantasy",Status=ManuscriptStatus.Published,
            PublicationSequenceNumber=i,CreatedAt=date,CompletedAt=date.AddDays(i),PublishedAt=date.AddDays(i+1)});
        if(active)new ManuscriptProgressionService(state).Create("The Lantern Letters",BookGenre.Fantasy);
        return state;
    }
    private static void LibraryTests()
    {
        foreach(int count in new[]{0,1,6,7,12,13,19,24,25})
        Test($"library circular slots preserve records for {count} publications",()=>
        {
            var state=LibraryFixture(count);var visible=PublicationCatalog.Visible(state.Manuscripts,12);
            Equal(Math.Min(count,12),visible.Count);Equal(count,state.Manuscripts.Count);
            foreach(var (slot,book) in visible)
            {
                Equal(slot,(int)((book.PublicationSequenceNumber-1)%12));
                Check(book.PublicationSequenceNumber+12>count);
            }
            if(count==13){Equal(13L,visible[0].PublicationSequenceNumber);Equal(2L,visible[1].PublicationSequenceNumber);Equal(7L,visible[6].PublicationSequenceNumber);}
            if(count==19)Equal(19L,visible[6].PublicationSequenceNumber);
            if(count==25)Equal(25L,visible[0].PublicationSequenceNumber);
        });
        Test("library dimensions fit slots preserve aspect and share shelf scale",()=>
        {
            foreach(int slots in new[]{6,10,20})
            {
                var config=LibraryLayoutConfig.Default with {BooksPerShelf=slots}; config.Validate();
                for(int i=0;i<config.Capacity;i++)
                {
                    var p=config.Book(i,30,50);var shelf=config.PublishedShelves[i/slots];double cell=shelf.Width/slots;
                    Check(p.X>=shelf.Left+i%slots*cell+config.SlotPadding-.00001);
                    Check(p.X+p.Width<=shelf.Left+(i%slots+1)*cell-config.SlotPadding+.00001);
                    Check(p.Y>=shelf.Top);Equal(shelf.Baseline,p.Y+p.Height);Check(Math.Abs(p.Width/p.Height-.6)<.00001);
                    Equal(config.Book(i%slots,30,50).Height,p.Height);
                }
            }
            var c=LibraryLayoutConfig.Default;var paper=c.Manuscript(240,130);
            Check(paper.X>=550 && paper.X+paper.Width<=960 && paper.Y>=85);Equal(280d,paper.Y+paper.Height);
            Check(Math.Abs(c.Book(0,86,150).X+43-379.1666667)<.00001);
            Throws(()=>(c with {BooksPerShelf=100}).Validate());
        });
        WithTemp(root=>Test("publication sequence migration and save restart retain slots and dates",()=>
        {
            var state=LibraryFixture(25);foreach(var m in state.Manuscripts)m.PublicationSequenceNumber=0;
            state.Manuscripts.Reverse();Check(PublicationCatalog.EnsureSequences(state.Manuscripts));
            Equal(1L,state.Manuscripts.Single(m=>m.Title=="Published book 1").PublicationSequenceNumber);
            Check(!PublicationCatalog.EnsureSequences(state.Manuscripts));
            var store=new PersistenceService(root);Check(store.Save("gameplay.json",state));
            var loaded=store.Load("gameplay.json",()=>new GameplayState());loaded.Normalize();
            Equal(25,loaded.Manuscripts.Count);Equal("Published book 25",PublicationCatalog.Visible(loaded.Manuscripts,12)[0].Title);
            Equal(state.Manuscripts[0].PublishedAt,loaded.Manuscripts[0].PublishedAt);
            Equal(state.Manuscripts[0].CompletedAt,loaded.Manuscripts[0].CompletedAt);
            Equal(0L,loaded.LifetimeWordCount);
        }));
        Test("publication date ties use stable identifiers and preserve assigned sequences",()=>
        {
            var state=LibraryFixture(3);foreach(var m in state.Manuscripts){m.PublicationSequenceNumber=0;m.PublishedAt=null;}
            state.Manuscripts.Reverse();PublicationCatalog.EnsureSequences(state.Manuscripts);
            Equal(1L,state.Manuscripts.Single(m=>m.Title.EndsWith("1")).PublicationSequenceNumber);
            var old=state.Manuscripts[0].PublicationSequenceNumber;state.Manuscripts[0].PublishedAt=DateTimeOffset.MinValue;
            Check(!PublicationCatalog.EnsureSequences(state.Manuscripts));Equal(old,state.Manuscripts[0].PublicationSequenceNumber);
            foreach(var m in state.Manuscripts)Equal(PublicationCatalog.Variant(m.Id,4),PublicationCatalog.Variant(m.Id,4));
        });
        WithTemp(root=>Test("library import preserves shelf canvas alpha and produces replaceable fallback resources",()=>
        {
            PrepareRepo(root);string folder=Path.Combine(root,"Artwork","Library");Directory.CreateDirectory(folder);
            Synthetic(Path.Combine(folder,"Bookshelf.png"),128,1);string generated=Path.Combine(root,"src","TyperMan","Assets","Generated");Directory.CreateDirectory(generated);
            var cache=new Dictionary<string,ImportCacheEntry>();var report=new ImportReport();LibraryImporter.Import(root,generated,generated,cache,report,false,false);
            Equal(0,report.Errors.Count);Equal("Processed",report.Animations.Single().Status);
            var shelf=FrameProcessor.LoadPng(Path.Combine(generated,"Library","Bookshelf.png"));Equal(128,shelf.PixelWidth);Equal((byte)0,FrameProcessor.Pixels(shelf)[3]);
            var fallback=FrameProcessor.LoadPng(Path.Combine(generated,"Library","Book.png"));Check(fallback.PixelHeight>fallback.PixelWidth);
            report=new();LibraryImporter.Import(root,generated,generated,cache,report,false,false);Equal("Unchanged",report.Animations.Single().Status);
            Synthetic(Path.Combine(folder,"BookRed.png"),128,1);report=new();LibraryImporter.Import(root,generated,generated,cache,report,false,false);
            Check(Directory.GetFiles(Path.Combine(generated,"Library"),"Book_*.png").Length==1);Check(!File.Exists(Path.Combine(generated,"Library","Book.png")));
        }));
    }
    private static void LibraryDesktopTests()
    {
        Test("library embedded shelf and per-book tooltips follow replacement without moving slots",()=>
        {
            var state=LibraryFixture(12,true);var view=new LibraryView();view.SetPreview(state,false);
            var window=new Window {Content=view,Width=400,Height=430,ShowActivated=false};window.Show();Pump();
            try
            {
                var scene=(Canvas)view.FindName("Scene");Equal(1254d,scene.Width);Equal(scene.Width,scene.Height);
                var contents=(Canvas)view.FindName("Contents");Equal(13,contents.Children.Count);
                var shelf=(Image)view.FindName("Bookshelf");Check(shelf.Source.IsFrozen);Equal(1254,((BitmapSource)shelf.Source).PixelWidth);
                var book=contents.Children.OfType<Image>().Single(i=>i.Name=="BookSlot0");var x=Canvas.GetLeft(book)+book.Width/2;var y=Canvas.GetTop(book)+book.Height;
                Equal("Published book 1",((Manuscript)((ToolTip)book.ToolTip).Content).Title);
                view.SetPreview(LibraryFixture(13,true),false);book=contents.Children.OfType<Image>().Single(i=>i.Name=="BookSlot0");
                Equal("Published book 13",((Manuscript)((ToolTip)book.ToolTip).Content).Title);Equal(x,Canvas.GetLeft(book)+book.Width/2);Equal(y,Canvas.GetTop(book)+book.Height);
                foreach(double size in new[]{300d,500d}){window.Width=size;window.Height=size;Pump();Equal(x,Canvas.GetLeft(book)+book.Width/2);Equal(y,Canvas.GetTop(book)+book.Height);}
                state.Active!.Status=ManuscriptStatus.AwaitingEditor;view.SetPreview(state,false);Equal(12,contents.Children.Count);
                Check(!contents.Children.OfType<Image>().Any(i=>i.Name=="ActiveManuscript"));
            }
            finally {window.Close();}
        });
        WithTemp(root=>Test("library responds to publication status and live manuscript tooltip progress",()=>
        {
            using var model=new MainViewModel(new PersistenceService(root));model.CreateBook("Library update",BookGenre.Poetry);
            var view=new LibraryView {DataContext=model};var window=new Window {Content=view,Width=350,Height=350,ShowActivated=false};window.Show();Pump();
            try
            {
                var contents=(Canvas)view.FindName("Contents");Equal(1,contents.Children.Count);
                var active=model.Game.Active!;model.Progression.CountWord();Check(active.ProgressLabel.StartsWith("1 /"));
                active.Status=ManuscriptStatus.AwaitingEditor;Equal(0,contents.Children.Count);
                active.PublishedAt=new DateTimeOffset(2025,2,3,0,0,0,TimeSpan.Zero);active.Status=ManuscriptStatus.Published;
                Equal(1,contents.Children.Count);Equal(1L,active.PublicationSequenceNumber);Check(model.Flush());
                var restored=new PersistenceService(root).Load("gameplay.json",()=>new GameplayState());Equal(1L,restored.Manuscripts[0].PublicationSequenceNumber);
            }
            finally {window.Close();}
        }));
    }
    // Isolated developer tool; deliberately never constructs MainViewModel or PersistenceService.
    private static int LibraryPreview(bool snapshots)
    {
        var app=new Application();app.Resources.MergedDictionaries.Add(new ResourceDictionary {Source=new Uri("/TyperMan;component/Resources/Styles.xaml",UriKind.Relative)});
        var view=new LibraryView();var counts=new ComboBox {ItemsSource=new[]{0,1,6,7,12,13,24,25},SelectedIndex=5,Width=100};
        var guides=new CheckBox {Content="Placement guides",IsChecked=true,Margin=new Thickness(12,0,0,0)};
        var active=new CheckBox {Content="Active manuscript",IsChecked=true,Margin=new Thickness(12,0,0,0)};
        void Update()=>view.SetPreview(LibraryFixture((int)counts.SelectedItem,active.IsChecked==true),guides.IsChecked==true);
        counts.SelectionChanged+=(_,_)=>Update();guides.Checked+=(_,_)=>Update();guides.Unchecked+=(_,_)=>Update();active.Checked+=(_,_)=>Update();active.Unchecked+=(_,_)=>Update();
        var toolbar=new StackPanel {Orientation=Orientation.Horizontal,Margin=new Thickness(10)};toolbar.Children.Add(new TextBlock {Text="Published books: ",VerticalAlignment=VerticalAlignment.Center});toolbar.Children.Add(counts);toolbar.Children.Add(guides);toolbar.Children.Add(active);
        var panel=new DockPanel();DockPanel.SetDock(toolbar,Dock.Top);panel.Children.Add(toolbar);panel.Children.Add(view);
        var window=new Window {Title="TyperMan isolated library preview - no saved data",Content=panel,Width=730,Height=800};
        if(!snapshots){window.Loaded+=(_,_)=>Update();app.Run(window);return 0;}
        window.Show();Update();Pump();string folder=Path.Combine(Environment.CurrentDirectory,".artwork-cache","previews","library");Directory.CreateDirectory(folder);
        foreach(int count in new[]{0,1,6,7,12,13,24,25})
        {
            foreach(bool overlay in new[]{false,true})
            {
                view.SetPreview(LibraryFixture(count,count>0),overlay);Pump();
                var image=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth),(int)Math.Ceiling(view.ActualHeight),96,96,PixelFormats.Pbgra32);image.Render(view);
                FrameProcessor.SavePng(image,Path.Combine(folder,$"books-{count:00}{(overlay?"-guides":"")}.png"));
            }
        }
        window.Close();app.Shutdown();Console.WriteLine("Library previews: "+folder);return 0;
    }
}

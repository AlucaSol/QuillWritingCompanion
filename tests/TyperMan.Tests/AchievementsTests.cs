using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using TyperMan.Core;
using TyperMan.ViewModels;
using TyperMan.Views;
using TyperMan.ArtworkImporter;
namespace TyperMan.Tests;
internal static partial class Program
{
    private static void AchievementsTests()
    {
        WithTemp(root=>Test("letter receipts update immediately persist once per ID and reset with gameplay",()=>
        {
            string path=Path.Combine(root,"TyperMan");Guid first=Guid.NewGuid(),second=Guid.NewGuid();
            using(var model=new MainViewModel(new PersistenceService(path)))
            {
                Equal("0",model.LifetimeLettersText);int updates=0;
                model.PropertyChanged+=(_,e)=>{if(e.PropertyName==nameof(model.LifetimeLettersText))updates++;};
                Check(model.Letters.Receive(first));Check(!model.Letters.Receive(first));Equal(1,updates);
                Equal(1L,model.Game.LifetimeLettersReceived);Equal(0L,model.Game.LifetimeWordCount);
                var saved=new PersistenceService(path).Load("gameplay.json",()=>new GameplayState());
                Equal(1L,saved.LifetimeLettersReceived);Check(saved.ReceivedLetterIds.Contains(first));
            }
            using(var restarted=new MainViewModel(new PersistenceService(path)))
            {
                Check(!restarted.Letters.Receive(first));Check(restarted.Letters.Receive(second));Equal("2",restarted.LifetimeLettersText);
                restarted.FactoryReset();Check(!restarted.Letters.Receive(Guid.NewGuid()));Check(!Directory.Exists(path));
            }
            using var fresh=new MainViewModel(new PersistenceService(path));Equal("0",fresh.LifetimeLettersText);Check(fresh.Letters.Receive(first));
        }));
        Test("letter lifetime total is independent of current content and old saves default to zero",()=>
        {
            var old=System.Text.Json.JsonSerializer.Deserialize<GameplayState>("{}");old!.Normalize();Equal(0L,old.LifetimeLettersReceived);
            var state=new GameplayState {LifetimeLettersReceived=42};state.Normalize();
            using var receipts=new LetterReceiptService(state);Check(receipts.Receive(Guid.NewGuid()));Equal(43L,state.LifetimeLettersReceived);
            state.Normalize();Equal(43L,state.LifetimeLettersReceived);Throws(()=>receipts.Receive(Guid.Empty));
        });
        WithTemp(root=>Test("first-open date initializes once and persists across restarts and first-launch completion",()=>
        {
            DateTimeOffset started;
            using(var model=new MainViewModel(new PersistenceService(root)))
            {
                started=model.Game.FirstOpenedAt??throw new Exception("Start date was not initialized.");
                Check((DateTimeOffset.Now-started).Duration()<TimeSpan.FromSeconds(5));model.CompleteFirstLaunch();
            }
            using var restored=new MainViewModel(new PersistenceService(root));Equal(started,restored.Game.FirstOpenedAt!.Value);
            Equal("Date started: "+started.ToString("dd/MM/yyyy",System.Globalization.CultureInfo.InvariantCulture),restored.DateStartedText);
        }));
        WithTemp(root=>Test("achievements use lifetime total and complete newest-first publication history beyond shelf capacity",()=>
        {
            var game=LibraryFixture(25);game.FirstOpenedAt=new DateTimeOffset(2024,7,19,0,0,0,TimeSpan.Zero);game.LifetimeWordCount=123456;
            game.Manuscripts.Add(new(){Title="Pending",Status=ManuscriptStatus.AwaitingEditor});
            var store=new PersistenceService(root);Check(store.Save("gameplay.json",game));
            using var model=new MainViewModel(store);Equal("Date started: 19/07/2024",model.DateStartedText);
            Equal(25,model.PublishedBooks.Count());Equal("Published book 25",model.PublishedBooks.First().Title);Equal("Published book 1",model.PublishedBooks.Last().Title);
            Equal(12,PublicationCatalog.Visible(model.Game.Manuscripts,12).Count);Equal(123456L,model.Game.LifetimeWordCount);
            int totalUpdates=0,historyUpdates=0;model.PropertyChanged+=(_,e)=>{if(e.PropertyName==nameof(model.LifetimeWordsText))totalUpdates++;if(e.PropertyName==nameof(model.PublishedBooks))historyUpdates++;};
            model.Progression.CountWord();Equal(123457L,model.Game.LifetimeWordCount);Check(totalUpdates>0);
            var pending=model.Game.Manuscripts.Last();pending.Status=ManuscriptStatus.Published;Equal(26,model.PublishedBooks.Count());Check(historyUpdates>0);
            Equal(pending.Id,model.PublishedBooks.First().Id);
        }));
        WithTemp(root=>Test("achievements and library toggle exclusively and home returns from either scene",()=>
        {
            using var model=new MainViewModel(new PersistenceService(root));int closes=0;model.MenuCloseRequested+=()=>closes++;
            model.ToggleLibraryCommand.Execute(null);Check(model.IsLibrary && !model.IsAchievements && !model.IsHome);
            model.AchievementsCommand.Execute(null);Check(model.IsAchievements && !model.IsLibrary && !model.IsHome);
            model.AchievementsCommand.Execute(null);Check(model.IsHome);
            model.AchievementsCommand.Execute(null);model.HomeCommand.Execute(null);Check(model.IsHome);
            model.AchievementsCommand.Execute(null);model.ToggleLibraryCommand.Execute(null);Check(model.IsLibrary && !model.IsAchievements);
            Equal(7,closes);
        }));
    }
    private static void AchievementsDesktopTests()
    {
        WithTemp(root=>Test("achievements embedded artwork clipped pages scrolling and live history render",()=>
        {
            var state=LibraryFixture(25);state.FirstOpenedAt=new DateTimeOffset(2024,7,19,0,0,0,TimeSpan.Zero);state.LifetimeWordCount=125000;
            var store=new PersistenceService(root);Check(store.Save("gameplay.json",state));using var model=new MainViewModel(store);
            var view=new AchievementsView {DataContext=model};var window=new Window {Content=view,Width=320,Height=280,ShowActivated=false,WindowStyle=WindowStyle.None};window.Show();Pump();
            try
            {
                var image=(Image)view.FindName("Book");Check(image.Source.IsFrozen);Equal(1254,((BitmapSource)image.Source).PixelWidth);
                var left=(ScrollViewer)view.FindName("LeftPage");Equal(105d,Canvas.GetLeft(left));Equal(175d,Canvas.GetTop(left));Equal(445d,left.Width);Equal(730d,left.Height);Check(left.ClipToBounds);
                var right=(ScrollViewer)view.FindName("RightPage");Check(right.ClipToBounds && right.ScrollableHeight>0);
                var list=(ItemsControl)view.FindName("PublishedTitles");Equal(25,list.Items.Count);Equal("Published book 25",((Manuscript)list.Items[0]).Title);
                right.ScrollToEnd();Pump();Check(right.VerticalOffset>0);right.ScrollToHome();Pump();
                Equal("Date started: 19/07/2024",((TextBlock)view.FindName("StartDate")).Text);
                model.Progression.CountWord();Pump();Equal(model.LifetimeWordsText,((TextBlock)view.FindName("LifetimeWords")).Text);
                var letters=(TextBlock)view.FindName("LifetimeLetters");Check(letters.Text.Contains(model.LifetimeLettersText));
                model.Letters.Receive(Guid.NewGuid());Pump();Check(letters.Text.Contains(model.LifetimeLettersText));
                Check(left.ClipToBounds);left.ScrollToEnd();Pump();left.ScrollToHome();Pump();
                var bitmap=new RenderTargetBitmap(640,560,192,192,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(view);
                FrameProcessor.SavePng(bitmap,Path.Combine(Environment.CurrentDirectory,".tools","previews","achievements.png"));
                model.AchievementsCommand.Execute(null);model.HomeCommand.Execute(null);Check(model.IsHome);
            }
            finally {window.Close();}
        }));
    }
}

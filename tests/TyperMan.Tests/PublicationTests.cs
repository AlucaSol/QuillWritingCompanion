using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using TyperMan.Core;
using TyperMan.Animation;
using TyperMan.ArtworkImporter;
using TyperMan.Services;
using TyperMan.ViewModels;
using TyperMan.Views;
namespace TyperMan.Tests;
internal static partial class Program
{
    private static void PublicationTests()
    {
        foreach(var (target,goal,partial) in new[]{(65,40,0),(65,40,5),(65,40,40),(65,40,55),(5000,5000,4999),(95000,5000,12345)})
        Test($"bulk completion matches ordinary accounting {partial}/{target} with goal {goal}",()=>
        {
            var when=new DateTimeOffset(2026,1,2,3,4,5,TimeSpan.Zero);
            var game=new GameplayState();var normal=new GameplayState();
            var bulk=new ManuscriptProgressionService(game,()=>when);var ordinary=new ManuscriptProgressionService(normal,()=>when);
            var book=bulk.Create("Bulk",BookGenre.Fantasy);var other=ordinary.Create("Normal",BookGenre.Fantasy);
            book.TargetWordCount=other.TargetWordCount=target;book.WritingGoalSize=other.WritingGoalSize=goal;
            for(int i=0;i<partial;i++)bulk.CountWord();for(int i=0;i<target;i++)ordinary.CountWord();
            int celebrations=0,updates=0;bulk.GoalCompleted+=()=>celebrations++;bulk.Changed+=()=>updates++;
            Check(ReferenceEquals(book,bulk.CompleteActiveManuscript()));
            Equal(normal.LifetimeWordCount,game.LifetimeWordCount);Equal(normal.LifetimeCompletedGoalCount,game.LifetimeCompletedGoalCount);
            Equal(normal.LifetimeCompletedManuscriptCount,game.LifetimeCompletedManuscriptCount);
            Equal(other.CompletedGoalCount,book.CompletedGoalCount);Equal(other.CompletedGoalWordCount,book.CompletedGoalWordCount);
            Equal(0,book.CurrentGoalWordCount);Equal(other.Status,book.Status);Equal(when,book.CompletedAt!.Value);Equal(when,book.SentToEditorAt!.Value);
            Equal(1,celebrations);Equal(1,updates);Check(game.Active is null && game.PendingNewManuscriptPrompt);
            Check(bulk.CompleteActiveManuscript() is null);Equal(1,celebrations);Equal((long)target,game.LifetimeWordCount);
        });
        WithTemp(root=>Test("central publication commits once and persists randomly selected artwork and dates",()=>
        {
            var game=new GameplayState();var progress=new ManuscriptProgressionService(game);var book=progress.Create("Persistent cover",BookGenre.Poetry);
            book.TargetWordCount=65;book.WritingGoalSize=40;
            var store=new PersistenceService(root);int choices=0,commits=0;
            var date=new DateTimeOffset(2026,2,3,4,5,6,TimeSpan.Zero);
            var publication=new PublicationService(game,()=>new[]{"books/a.png","books/b.png"},()=>{commits++;Check(store.Save("gameplay.json",game));},count=>{choices++;Equal(2,count);return 1;},()=>date);
            Check(!publication.Publish(book));Equal(0,choices);progress.CompleteActiveManuscript();var completed=book.CompletedAt;
            Check(publication.Publish(book));Equal("books/b.png",book.BookArtworkId);Equal(1L,book.PublicationSequenceNumber);Equal(date,book.PublishedAt!.Value);
            Check(!publication.Publish(book));Equal(1,choices);Equal(1,commits);Equal(completed,book.CompletedAt);
            var restored=store.Load("gameplay.json",()=>new GameplayState());restored.Normalize();
            Equal("books/b.png",restored.Manuscripts[0].BookArtworkId);Equal(1L,restored.Manuscripts[0].PublicationSequenceNumber);
            new PublicationService(restored,()=>new[]{"new","books/b.png","books/a.png"},()=>throw new Exception("Unexpected save"),_=>throw new Exception("Unexpected reroll")).AssignMissingArtwork();
            Equal(65L,restored.LifetimeWordCount);Equal(2L,restored.LifetimeCompletedGoalCount);Equal(1,restored.Manuscripts.Count);
        }));
        Test("existing published records receive artwork only once",()=>
        {
            var game=LibraryFixture(13);int choices=0,commits=0;
            var publication=new PublicationService(game,()=>new[]{"a","b"},()=>commits++,_=>choices++%2);
            Check(publication.AssignMissingArtwork());Check(!publication.AssignMissingArtwork());Equal(13,choices);Equal(1,commits);
            Equal(13,game.Manuscripts.Count);Equal(13L,PublicationCatalog.Visible(game.Manuscripts,12)[0].PublicationSequenceNumber);
        });
        WithTemp(root=>Test("book importer prefers Artwork Books and keeps artwork IDs stable when variants are added",()=>
        {
            PrepareRepo(root);string library=Path.Combine(root,"Artwork","Library"),books=Path.Combine(root,"Artwork","Books");Directory.CreateDirectory(library);Directory.CreateDirectory(books);
            Synthetic(Path.Combine(library,"Bookshelf.png"),128,1);Synthetic(Path.Combine(library,"BookLegacy.png"),128,1);
            Synthetic(Path.Combine(books,"zebra.png"),256,1);string generated=Path.Combine(root,"src","TyperMan","Assets","Generated");Directory.CreateDirectory(generated);
            var cache=new Dictionary<string,ImportCacheEntry>();var report=new ImportReport();LibraryImporter.Import(root,generated,generated,cache,report,false,false);Equal(0,report.Errors.Count);
            LibraryAssets Read()=>JsonSerializer.Deserialize<LibraryAssets>(File.ReadAllText(Path.Combine(generated,"Library","assets.json")),AnimationManifest.Json)!;
            var before=Read().Books.Single();Equal("books/zebra.png",before.ArtworkId);Check(!File.Exists(Path.Combine(generated,"Library","Book.png")));
            Synthetic(Path.Combine(books,"aardvark.png"),128,1);report=new();LibraryImporter.Import(root,generated,generated,cache,report,false,false);
            var after=Read();Equal(2,after.Books.Count);Equal(before.Resource,after.Books.Single(b=>b.ArtworkId==before.ArtworkId).Resource);
            string save=Path.Combine(root,"player","TyperMan");var store=new PersistenceService(save);store.Save("gameplay.json",LibraryFixture(13));store.DisableSaving();store.DeleteApplicationData();
            Check(File.Exists(Path.Combine(generated,before.Resource)));Check(File.Exists(Path.Combine(books,"zebra.png")));
        }));
    }
    private static void PublicationDesktopTests()
    {
        Test("all five imported book images are embedded and fit every slot",()=>
        {
            var service=LibraryResourceService.Shared;Equal(5,service.Assets.Books.Count);
            foreach(var asset in service.Assets.Books)
            {
                Check(asset.ArtworkId.StartsWith("books/book"));var image=service.Get(asset);Check(image.IsFrozen);
                Check(image.PixelWidth<=512 && image.PixelHeight<=512);
                var pixels=FrameProcessor.Pixels(image);Check(Enumerable.Range(0,pixels.Length/4).Any(i=>pixels[i*4+3]==0));
                for(int slot=0;slot<12;slot++)
                {
                    var p=LibraryLayoutConfig.Default.Book(slot,asset.Width,asset.Height);var shelf=LibraryLayoutConfig.Default.PublishedShelves[slot/6];
                    Check(p.X>=shelf.Left && p.X+p.Width<=shelf.Right && p.Y>=shelf.Top);Equal(shelf.Baseline,p.Y+p.Height);
                    Check(Math.Abs(p.Width/p.Height-(double)asset.Width/asset.Height)<.000001);
                }
                var book=new Manuscript {BookArtworkId=asset.ArtworkId};Check(ReferenceEquals(asset,service.BookFor(book)));
            }
        });
        WithTemp(root=>Test("Internal completion command publishes, closes menu, updates tooltips and survives 25 publications and restart",()=>
        {
            using var model=new MainViewModel(new PersistenceService(root));model.Settings.TrackingEnabled=true;model.Character.Track(true);
            var view=new LibraryView {DataContext=model};var window=new Window {Content=view,Width=400,Height=430,ShowActivated=false};
            var settings=new SettingsWindow {DataContext=model};model.MenuCloseRequested+=settings.CloseMenu;window.Show();Pump();
            try
            {
                var popup=(Popup)settings.FindName("SettingsPopup");var command=model.CompleteBookCommand;
                popup.IsOpen=true;Pump();Check(!command.CanExecute(null));popup.IsOpen=false;
                int celebrated=0,closed=0;model.CelebrationRequested+=()=>celebrated++;model.MenuCloseRequested+=()=>closed++;
                for(int i=1;i<=25;i++)
                {
                    model.CreateBook("Book "+i,BookGenre.Poetry);var book=model.Game.Active!;book.TargetWordCount=65;book.WritingGoalSize=40;
                    model.Progression.CountWord();popup.IsOpen=true;Pump();Check(command.CanExecute(null));
                    model.Input(InputCategory.WritingInput);int beforeCelebration=celebrated;
                    command.Execute(null);Pump();Check(!popup.IsOpen);Check(!command.CanExecute(null));Check(model.Game.Active is null);
                    Check(celebrated-beforeCelebration<=1);model.Input(InputCategory.Space);Equal((long)i*65,model.Game.LifetimeWordCount);
                    Equal(ManuscriptStatus.Published,book.Status);Equal(65,book.EffectiveWordCount);Equal((long)i,book.PublicationSequenceNumber);
                    Check(book.CompletedAt.HasValue && book.PublishedAt.HasValue && book.SentToEditorAt.HasValue);Check(book.BookArtworkId is not null);
                    var contents=(Canvas)view.FindName("Contents");Equal(Math.Min(i,12),contents.Children.Count);
                    var shown=contents.Children.OfType<Image>().Single(im=>im.Name=="BookSlot"+((i-1)%12));
                    var tooltip=(ToolTip)shown.ToolTip;Check(ReferenceEquals(book,tooltip.Content));
                    Check(ReferenceEquals(shown.Source,LibraryResourceService.Shared.Get(LibraryResourceService.Shared.BookFor(book))));
                    tooltip.IsOpen=true;Pump();var presenter=(StackPanel)tooltip.ContentTemplate.LoadContent();presenter.DataContext=book;
                    Equal("65 words",book.PublishedWordCountLabel);Equal(3,presenter.Children.Count);tooltip.IsOpen=false;
                    model.CompleteBookCommand.Execute(null);Equal((long)i*65,model.Game.LifetimeWordCount);
                    int requested=0;void Request()=>requested++;model.NewBookRequested+=Request;Check(model.HandleCog());Equal(1,requested);model.NewBookRequested-=Request;
                }
                Equal(25,closed);Check(celebrated<=25);Equal(50L,model.Game.LifetimeCompletedGoalCount);Equal(25L,model.Game.LifetimeCompletedManuscriptCount);
                Check(model.Flush());using var restarted=new MainViewModel(new PersistenceService(root));Equal(25,restarted.Game.Manuscripts.Count);
                foreach(var book in model.Game.Manuscripts){var copy=restarted.Game.Manuscripts.Single(m=>m.Id==book.Id);Equal(book.BookArtworkId,copy.BookArtworkId);Equal(book.PublicationSequenceNumber,copy.PublicationSequenceNumber);}
                Equal("Book 25",PublicationCatalog.Visible(restarted.Game.Manuscripts,12)[0].Title);
            }
            finally {settings.Close();window.Close();}
        }));
    }
}

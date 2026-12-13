using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TyperMan.Core;
using TyperMan.ArtworkImporter;
using TyperMan.Services;
using TyperMan.ViewModels;
using TyperMan.Views;

namespace TyperMan.Tests;
internal static partial class Program
{
    private sealed class EditorialFixture
    {
        public DateTimeOffset Now=new(2026,1,1,0,0,0,TimeSpan.Zero);
        public GameplayState Game;
        public ManuscriptProgressionService Progress;
        public EditorialService Editor;
        public int Commits,Publications;
        public string Saved="";
        public EditorialFixture(GameplayState? restored=null)
        {
            Game=restored??new();Game.Normalize();
            Progress=new(Game,()=>Now);
            var publication=new PublicationService(Game,()=>new[]{"books/a.png","books/b.png"},()=>throw new Exception("Publication must join the letter transaction"),_=>0,()=>Now);
            Editor=new(Game,new LetterReceiptService(Game),m=>{Publications++;return publication.Publish(m,false);},()=>{Commits++;Saved=JsonSerializer.Serialize(Game);},()=>Now);
        }
        public Manuscript Submit(string title="Book")
        {
            var book=Progress.Create(title,BookGenre.Fantasy);book.TargetWordCount=20;book.WritingGoalSize=10;
            Progress.CompleteActiveManuscript();return book;
        }
    }
    private static void EditorialTests()
    {
        Test("editorial completion assigns a real 60-hour deadline and permits another manuscript",()=>
        {
            var f=new EditorialFixture();var first=f.Submit();
            Equal(ManuscriptStatus.AwaitingEditor,first.Status);Equal(f.Now,first.CompletedAt!.Value);Equal(f.Now,first.SentToEditorAt!.Value);
            Equal(f.Now+EditorialConfig.ResponseDelay,first.EditorialResponseAt!.Value);Check(f.Game.Active is null);
            f.Submit("Second");Equal(2,f.Game.Manuscripts.Count);Equal(40L,f.Game.LifetimeWordCount);
            f.Now+=EditorialConfig.ResponseDelay-TimeSpan.FromTicks(1);f.Editor.Check();Equal(0,f.Game.Inbox.Count);
            f.Now+=TimeSpan.FromTicks(1);f.Editor.Check();Equal(2,f.Game.Inbox.Count);Equal(2L,f.Game.LifetimeLettersReceived);
            Check(f.Game.Manuscripts.All(m=>m.Status==ManuscriptStatus.Accepted));Equal(0,f.Publications);
            f.Editor.Check();f.Editor.Check();Equal(2L,f.Game.LifetimeLettersReceived);Equal(2,f.Game.Inbox.Count);
        });
        Test("offline restart accepts all due submissions without duplicating saved letters",()=>
        {
            var f=new EditorialFixture();f.Submit();f.Now+=TimeSpan.FromHours(2);f.Submit();
            var restored=JsonSerializer.Deserialize<GameplayState>(JsonSerializer.Serialize(f.Game))!;
            var next=new EditorialFixture(restored){Now=f.Now+TimeSpan.FromDays(4)};next.Editor.Check();
            Equal(2,next.Game.Inbox.Count);Check(next.Game.Inbox.All(l=>!l.IsRead && l.Body.Contains("author's copy")));
            var again=new EditorialFixture(JsonSerializer.Deserialize<GameplayState>(next.Saved)){Now=next.Now};again.Editor.Check();
            Equal(2L,again.Game.LifetimeLettersReceived);Equal(2,again.Game.Inbox.Count);Equal(0,again.Publications);
        });
        Test("legacy waiting deadlines use persisted submission or completion dates",()=>
        {
            var f=new EditorialFixture();var a=f.Submit();var b=f.Submit();a.EditorialResponseAt=b.EditorialResponseAt=null;b.SentToEditorAt=null;
            var completion=a.CompletedAt!.Value;f.Now+=TimeSpan.FromHours(61);f.Editor.Check();
            Equal(completion+EditorialConfig.ResponseDelay,a.EditorialResponseAt!.Value);Equal(a.EditorialResponseAt,b.EditorialResponseAt);
            Equal(2,f.Game.Inbox.Count);Equal(ManuscriptStatus.Accepted,b.Status);
        });
        Test("acceptance opening commits publication and read receipt together exactly once",()=>
        {
            var f=new EditorialFixture();var book=f.Submit();f.Now+=EditorialConfig.ResponseDelay;f.Editor.Check();var letter=f.Game.Inbox.Single();
            Check(f.Editor.Open(letter.LetterId));Equal(1,f.Publications);Equal(ManuscriptStatus.Published,book.Status);
            Equal(1L,book.PublicationSequenceNumber);Equal("books/a.png",book.BookArtworkId);Equal(f.Now,book.PublishedAt!.Value);
            var snapshot=JsonSerializer.Deserialize<GameplayState>(f.Saved)!;
            Check(snapshot.Inbox.Single().IsRead && snapshot.Inbox.Single().AssociatedActionCompleted);
            Equal(ManuscriptStatus.Published,snapshot.Manuscripts.Single().Status);
            var firstRead=letter.FirstReadAt;var expiry=letter.DeleteAt;
            f.Now+=TimeSpan.FromHours(3);Check(f.Editor.Open(letter.LetterId));Equal(1,f.Publications);
            Equal(firstRead,letter.FirstReadAt);Equal(expiry,letter.DeleteAt);Equal(1L,f.Game.LifetimeLettersReceived);
            var restart=new EditorialFixture(snapshot){Now=f.Now};Check(restart.Editor.Open(letter.LetterId));Equal(0,restart.Publications);
        });
        Test("read expiry removes only inbox content while unread mail never expires",()=>
        {
            var f=new EditorialFixture();f.Submit("Read");f.Submit("Unread");f.Now+=EditorialConfig.ResponseDelay;f.Editor.Check();
            var read=f.Game.Inbox[0];var unread=f.Game.Inbox[1];f.Editor.Open(read.LetterId);
            Equal(f.Now+EditorialConfig.ReadRetention,f.Editor.NextDeadline!.Value);
            f.Now+=EditorialConfig.ReadRetention-TimeSpan.FromTicks(1);f.Editor.Check();Equal(2,f.Game.Inbox.Count);
            f.Now+=TimeSpan.FromTicks(1);f.Editor.Check();Equal(unread.LetterId,f.Game.Inbox.Single().LetterId);
            f.Now+=TimeSpan.FromDays(365);f.Editor.Check();Equal(1,f.Game.Inbox.Count);Equal(2L,f.Game.LifetimeLettersReceived);
            Equal(2,f.Game.Manuscripts.Count);Equal(1,f.Game.Manuscripts.Count(m=>m.Status==ManuscriptStatus.Published));
            Check(f.Editor.NextDeadline is null);Check(!f.Editor.Open(read.LetterId));
        });
        Test("startup expires read letters offline and preserves lifetime receipt identities",()=>
        {
            var f=new EditorialFixture();f.Submit();f.Now+=EditorialConfig.ResponseDelay;f.Editor.Check();f.Editor.Open(f.Game.Inbox.Single().LetterId);
            var next=new EditorialFixture(JsonSerializer.Deserialize<GameplayState>(f.Saved)){Now=f.Now+TimeSpan.FromDays(1)};next.Editor.Check();
            Equal(0,next.Game.Inbox.Count);Equal(1L,next.Game.LifetimeLettersReceived);Equal(1,next.Game.ReceivedLetterIds.Count);
            next.Editor.Check();Equal(0,next.Game.Inbox.Count);
        });
        Test("inbox sorts newest unread first and most recently read last",()=>
        {
            var f=new EditorialFixture();
            var old=new Letter {LetterType="General",ReceivedAt=f.Now,Body="Old"};
            var recent=new Letter {LetterType="General",ReceivedAt=f.Now+TimeSpan.FromMinutes(1),Body="Recent"};
            var newest=new Letter {LetterType="General",ReceivedAt=f.Now+TimeSpan.FromMinutes(2),Body="Newest"};
            f.Game.Inbox.AddRange([old,recent,newest]);Equal(newest,f.Editor.OrderedInbox.First());
            f.Editor.Open(recent.LetterId);Equal(recent,f.Editor.OrderedInbox.Last());
            f.Now+=TimeSpan.FromMinutes(3);f.Editor.Open(newest.LetterId);
            Check(f.Editor.OrderedInbox.SequenceEqual(new[]{old,recent,newest}));
        });
        Test("accelerator targets latest submission without extending shorter deadlines or accepting",()=>
        {
            var f=new EditorialFixture();var first=f.Submit();f.Now+=TimeSpan.FromHours(1);var latest=f.Submit();var completed=latest.CompletedAt;
            f.Editor.Accelerate();Equal(f.Now+EditorialConfig.AcceleratedDelay,latest.EditorialResponseAt!.Value);
            Equal(completed,latest.CompletedAt);Equal(ManuscriptStatus.AwaitingEditor,latest.Status);Equal(0,f.Game.Inbox.Count);
            Equal(first.SentToEditorAt+EditorialConfig.ResponseDelay,first.EditorialResponseAt);
            f.Now+=TimeSpan.FromSeconds(20);var deadline=latest.EditorialResponseAt;f.Editor.Accelerate();Equal(deadline,latest.EditorialResponseAt);
            f.Now+=TimeSpan.FromSeconds(10);f.Editor.Check();Equal(ManuscriptStatus.Accepted,latest.Status);Equal(ManuscriptStatus.AwaitingEditor,first.Status);
        });
        Test("letter content is a persisted snapshot and unsuccessful publication leaves mail unread",()=>
        {
            var f=new EditorialFixture();var book=f.Submit("Fern");f.Now+=EditorialConfig.ResponseDelay;
            var editor=new EditorialService(f.Game,new LetterReceiptService(f.Game),_=>false,()=>{},()=>f.Now,new LetterContentService(["Hello {Title}"]));
            editor.Check();var letter=f.Game.Inbox.Single();Equal("Hello Fern",letter.Body);book.Title="Moss";
            editor.Check();Equal("Hello Fern",letter.Body);Check(!editor.Open(letter.LetterId));Check(!letter.IsRead && !letter.AssociatedActionCompleted);
        });
        WithTemp(root=>Test("letters importer validates matching canvases embeds UTF8 templates and skips unchanged files",()=>
        {
            PrepareRepo(root);string source=Path.Combine(root,"Artwork","Letters"),generated=Path.Combine(root,"generated"),stage=Path.Combine(root,"stage");
            Directory.CreateDirectory(source);Synthetic(Path.Combine(source,"Mailbox_Empty.png"),128,1);Synthetic(Path.Combine(source,"Mailbox_Mail.png"),128,1);
            string templates=Path.Combine(source,"Templates","EditorialAcceptance");Directory.CreateDirectory(templates);File.WriteAllText(Path.Combine(templates,"welcome.txt"),"Congratulations, {Title}!");
            var report=new ImportReport();LettersImporter.Import(root,generated,generated,report,false,false);Equal(0,report.Errors.Count);Equal("Processed",report.Animations.Single().Status);
            Check(File.ReadAllBytes(Path.Combine(source,"Mailbox_Mail.png")).SequenceEqual(File.ReadAllBytes(Path.Combine(generated,"Letters","Mailbox_Mail.png"))));
            report=new();LettersImporter.Import(root,stage,generated,report,false,false);Equal("Unchanged",report.Animations.Single().Status);
            File.WriteAllText(Path.Combine(templates,"welcome.txt"),"Updated");report=new();LettersImporter.Import(root,stage,generated,report,false,true);
            Equal("Validated",report.Animations.Single().Status);Check(!Directory.Exists(Path.Combine(generated,"Letters","Templates")));
            Synthetic(Path.Combine(source,"Mailbox_Mail.png"),256,1);report=new();LettersImporter.Import(root,stage,generated,report,false,false);Equal(1,report.Errors.Count);
            Equal(128,FrameProcessor.LoadPng(Path.Combine(generated,"Letters","Mailbox_Mail.png")).PixelWidth);
        }));
    }
    private static void EditorialDesktopTests()
    {
        WithTemp(root=>Test("editorial commands persist deadlines and scene navigation preserves tracking and gameplay",()=>
        {
            root=Path.Combine(root,"TyperMan");
            using var model=new MainViewModel(new PersistenceService(root));int closed=0;model.MenuCloseRequested+=()=>closed++;
            Check(!model.SendToEditorCommand.CanExecute(null) && !model.AccelerateEditorCommand.CanExecute(null));
            model.CreateBook("Editorial UI",BookGenre.Poetry);var manuscript=model.Game.Active!;
            model.SendToEditorCommand.Execute(null);Equal(ManuscriptStatus.AwaitingEditor,manuscript.Status);Check(!model.HasActiveManuscript);
            Check(!model.Library.Contains(manuscript));Check(model.AccelerateEditorCommand.CanExecute(null));model.AccelerateEditorCommand.Execute(null);
            Check(manuscript.EditorialResponseAt<=DateTimeOffset.UtcNow+EditorialConfig.AcceleratedDelay);
            var saved=new PersistenceService(root).Load("gameplay.json",()=>new GameplayState());Equal(manuscript.EditorialResponseAt,saved.Manuscripts.Single().EditorialResponseAt);
            model.LettersCommand.Execute(null);Check(model.IsLetters && !model.IsHome && !model.IsLibrary && !model.IsAchievements);
            model.Progression.CountWord();Equal(1L,model.Game.CurrentUnassignedWordCount);
            model.LettersCommand.Execute(null);Check(model.IsHome);model.LettersCommand.Execute(null);model.HomeCommand.Execute(null);Check(model.IsHome);Equal(6,closed);
            model.FactoryReset();model.Dispose();Check(!File.Exists(Path.Combine(root,"gameplay.json")));
            using var fresh=new MainViewModel(new PersistenceService(root));Equal(0,fresh.Game.Inbox.Count);Equal(0L,fresh.Game.LifetimeLettersReceived);Check(!fresh.Editorial.CanAccelerate);
        }));
        WithTemp(root=>Test("letters view mailbox selection publication expiry and achievements update together",()=>
        {
            using var model=new MainViewModel(new PersistenceService(root));model.CreateBook("A letter book",BookGenre.Fantasy);model.SendToEditorCommand.Execute(null);
            var manuscript=model.Game.Manuscripts.Single();manuscript.EditorialResponseAt=DateTimeOffset.UtcNow-TimeSpan.FromSeconds(1);model.Editorial.Check();
            var letter=model.Game.Inbox.Single();Check(!model.Library.Contains(manuscript));Equal("1",model.LifetimeLettersText);
            var view=new LettersView {DataContext=model};var window=new Window {Content=view,Width=320,Height=280,ShowActivated=false,WindowStyle=WindowStyle.None};window.Show();Pump();
            try
            {
                var inbox=(Border)view.FindName("InboxPanel");var reader=(Border)view.FindName("Reader");var mailbox=(Button)view.FindName("MailboxButton");var image=(Image)view.FindName("MailboxImage");
                Equal(Visibility.Collapsed,inbox.Visibility);Check(image.Source.IsFrozen);var unreadImage=image.Source;
                mailbox.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();Equal(Visibility.Visible,inbox.Visibility);
                var subjects=(ItemsControl)view.FindName("Subjects");Equal(1,subjects.Items.Count);
                var presenter=(ContentPresenter)subjects.ItemContainerGenerator.ContainerFromIndex(0);presenter.ApplyTemplate();
                var button=(Button)VisualTreeHelper.GetChild(presenter,0);button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
                Equal(Visibility.Visible,reader.Visibility);Check(((TextBlock)view.FindName("Body")).Text.Contains("author's copy"));
                Equal(ManuscriptStatus.Published,manuscript.Status);Equal(1,model.PublishedBooks.Count());Check(!ReferenceEquals(unreadImage,image.Source));
                Check(ReferenceEquals(image.Source,LetterResources.Mailbox(false)));Check(letter.IsRead);
                var bitmap=new RenderTargetBitmap(640,560,192,192,PixelFormats.Pbgra32);bitmap.Render(view);
                FrameProcessor.SavePng(bitmap,Path.Combine(Environment.CurrentDirectory,".tools","previews","letters.png"));
                letter.DeleteAt=DateTimeOffset.UtcNow-TimeSpan.FromSeconds(1);model.Editorial.Check();Pump();
                Equal(Visibility.Collapsed,reader.Visibility);Equal(Visibility.Visible,((TextBlock)view.FindName("Empty")).Visibility);
                Equal(0,subjects.Items.Count);Equal("1",model.LifetimeLettersText);Equal(1,model.PublishedBooks.Count());
            }
            finally{window.Close();}
        }));
        Test("central dispatcher scheduler processes a deadline without input or a scene change",()=>
        {
            var game=new GameplayState();var progress=new ManuscriptProgressionService(game);var book=progress.Create("Timed",BookGenre.Poetry);progress.CompleteActiveManuscript();
            book.EditorialResponseAt=DateTimeOffset.UtcNow+TimeSpan.FromMilliseconds(50);
            var service=new EditorialService(game,new LetterReceiptService(game),_=>false,()=>{});
            using(var scheduler=new EditorialScheduler(service))
            {
                var frame=new DispatcherFrame();var stop=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(200)};
                stop.Tick+=(_,_)=>{stop.Stop();frame.Continue=false;};stop.Start();Dispatcher.PushFrame(frame);
                Equal(ManuscriptStatus.Accepted,book.Status);Equal(1,game.Inbox.Count);Check(service.NextDeadline is null);
            }
        });
    }
}

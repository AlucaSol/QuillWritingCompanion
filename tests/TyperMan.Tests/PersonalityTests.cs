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
    private static void PersonalityTests()
    {
        Test("reading full correspondence frees space immediately without restarting an existing deadline",()=>
        {
            var now=DateTimeOffset.UtcNow;var game=LibraryFixture(1);game.Manuscripts[0].PublishedAt=now;
            var editor=new EditorialService(game,new(game),_=>throw new Exception("Fan mail published a book"),()=>{},()=>now,new(CorrespondenceCatalogue(),()=>0),chance:()=>1);
            for(int i=0;i<3;i++)editor.ReceiveFan();
            Check(!editor.CanReceiveFan && game.NextFanMailAt is null);Equal(3,game.Inbox.Count);
            var a=game.Inbox[0];editor.Open(a.LetterId);Check(editor.CanReceiveFan);
            Equal(now.AddHours(18),game.NextFanMailAt!.Value);Equal(3,game.Inbox.Count);
            var deadline=game.NextFanMailAt;var expiry=a.DeleteAt;now=now.AddHours(1);
            editor.Open(game.Inbox[1].LetterId);editor.Open(a.LetterId);Equal(deadline,game.NextFanMailAt);Equal(expiry,a.DeleteAt);
            editor.ReceiveFan();Equal(4,game.Inbox.Count);Equal(2,game.Inbox.Count(l=>!l.IsRead));
            now=expiry!.Value;editor.Check();Check(!game.Inbox.Contains(a));Equal(4L,game.LifetimeLettersReceived);
        });
        Test("offline catch-up allows one unusual letter with combined unread capacity and no publication",()=>
        {
            var now=DateTimeOffset.UtcNow;var game=LibraryFixture(1);game.Manuscripts[0].PublishedAt=now;int publishes=0;
            var editor=new EditorialService(game,new(game),_=>{publishes++;return true;},()=>{},()=>now,new(CorrespondenceCatalogue(),()=>0),chance:()=>0);
            editor.Check();now=now.AddYears(2);editor.Check();
            Equal(3,game.Inbox.Count);Equal(1,game.Inbox.Count(l=>l.LetterType=="Unusual"));Equal(2,game.Inbox.Count(l=>l.LetterType=="FanMail"));
            Check(!editor.CanReceiveUnusual);var unusual=game.Inbox.Single(l=>l.LetterType=="Unusual");var body=unusual.Body;
            editor.Open(unusual.LetterId);Equal(0,publishes);Check(editor.CanReceiveUnusual);Equal(now.AddHours(18),game.NextFanMailAt!.Value);
            editor.ReceiveUnusual();Equal(4,game.Inbox.Count);Equal(1,game.Inbox.Count(l=>l.LetterType=="Unusual" && !l.IsRead));
            editor.ReceiveUnusual();Equal(4L,game.LifetimeLettersReceived);Equal(body,unusual.Body);
            var restored=JsonSerializer.Deserialize<GameplayState>(JsonSerializer.Serialize(game))!;restored.Normalize();
            Equal(body,restored.Inbox.First(l=>l.LetterId==unusual.LetterId).Body);Equal(4L,restored.LifetimeLettersReceived);
        });
        Test("unusual chance boundary and forced receipt respect visible books and unread unusual limit",()=>
        {
            foreach(var (chance,expected) in new[]{(0.099,"Unusual"),(0.1,"FanMail"),(0.999,"FanMail")})
            {
                var game=LibraryFixture(25);var editor=new EditorialService(game,new(game),_=>false,()=>{},content:new(CorrespondenceCatalogue(),()=>0),chance:()=>chance);
                editor.ReceiveFan();var letter=game.Inbox.Single();Equal(expected,letter.LetterType);
                Check(PublicationCatalog.Visible(game.Manuscripts,LibraryLayoutConfig.Default.Capacity).Values.Any(m=>m.Id==letter.AssociatedManuscriptId));
            }
            var empty=new GameplayState();var noBooks=new EditorialService(empty,new(empty),_=>false,()=>{},content:new(CorrespondenceCatalogue()));
            Check(!noBooks.CanReceiveUnusual);noBooks.ReceiveUnusual();Equal(0,empty.Inbox.Count);
            var full=LibraryFixture(1);var service=new EditorialService(full,new(full),_=>false,()=>{},content:new(CorrespondenceCatalogue()),chance:()=>1);
            service.ReceiveUnusual();Check(!service.CanReceiveUnusual);service.ReceiveFan();service.ReceiveFan();
            Equal(3,full.Inbox.Count);Equal(1,full.Inbox.Count(l=>l.LetterType=="Unusual"));
        });
        Test("all six unusual categories assemble only their own components and personalise saved snapshots",()=>
        {
            var source=CorrespondenceCatalogue();
            foreach(var category in source.Pools.Where(p=>p.Key.StartsWith("Unusual/")))
            {
                var c=CorrespondenceCatalogue();foreach(var key in c.Pools.Keys.Where(k=>k.StartsWith("Unusual/") && k!=category.Key).ToArray())c.Pools.Remove(key);
                var game=LibraryFixture(1);game.Manuscripts[0].Title="The Clockwork Fern";
                var letter=new LetterContentService(c,()=>0).Compose(game.Manuscripts[0],game,DateTimeOffset.UtcNow,true,true);
                Equal(category.Key.Split('/')[1],letter.WritingStyle);Equal("Unusual",letter.LetterType);
                Check(letter.Body.Contains(category.Value["Names"][0]));Check(!letter.Body.Contains("{BookTitle}"));
                Equal(1,game.LastLetterParagraphs.Count);Check(game.LastLetterParagraphs.ContainsKey(category.Key));
            }
        });
        Test("welcome category selects highest UTC threshold and ignores first launch short or future absence",()=>
        {
            var now=new DateTimeOffset(2026,12,1,0,0,0,TimeSpan.Zero);
            Equal<string?>(null,SpeechBubbleService.WelcomeCategory(null,now));Equal<string?>(null,SpeechBubbleService.WelcomeCategory(now.AddDays(1),now));
            foreach(var (days,category) in SpeechConfig.WelcomeThresholds)
            {
                Equal(category,SpeechBubbleService.WelcomeCategory(now.AddDays(-days),now));
                Check(category!=SpeechBubbleService.WelcomeCategory(now.AddDays(-days).AddTicks(1),now));
            }
            Equal("OneMonth",SpeechBubbleService.WelcomeCategory(now.AddDays(-35),now));
            Equal<string?>(null,SpeechBubbleService.WelcomeCategory(now.AddHours(-23.99),now));
        });
        Test("embedded dialogue contains all 72 supplied responses and state choices avoid immediate repetition",()=>
        {
            var c=DialogueResources.Catalogue;Equal(12,c.Collections.Count);Equal(72,c.Collections.Values.Sum(a=>a.Length));
            var now=DateTimeOffset.UtcNow;var speech=new SpeechBubbleService(c,null,()=>now,_=>0);speech.SetAvailable(true);
            foreach(var state in Enum.GetValues<CharacterState>())
            {
                Check(speech.TryThought(state));var first=speech.Text!;Check(c.Collections["Thoughts/"+state].Contains(first));
                now+=TimeSpan.FromSeconds(5);Check(speech.TryThought(state));Check(speech.Text!=first);now+=TimeSpan.FromSeconds(5);
            }
        });
        Test("speech cooldown ignored clicks and pin cannot extend a bubble or change dialogue",()=>
        {
            var now=DateTimeOffset.UtcNow;var speech=new SpeechBubbleService(DialogueResources.Catalogue,null,()=>now,_=>0);speech.SetAvailable(true);
            Check(!speech.TryThought(CharacterState.Sleeping,true));Check(speech.TryThought(CharacterState.Sleeping));var text=speech.Text;
            now+=TimeSpan.FromSeconds(4);Check(!speech.TryThought(CharacterState.Typing));Equal(text,speech.Text);
            now+=TimeSpan.FromMilliseconds(300);Check(!speech.IsActive);Check(!speech.TryThought(CharacterState.Idle));
            now+=TimeSpan.FromMilliseconds(700);Check(speech.TryThought(CharacterState.Typing));
            speech.SetAvailable(false);Check(speech.Text is null);Check(!speech.TryThought(CharacterState.Idle));Check(speech.WelcomeWait is null);
        });
        Test("welcome waits for visible home without modal dialogs and runs only once with shared cooldown",()=>
        {
            var now=DateTimeOffset.UtcNow;var speech=new SpeechBubbleService(DialogueResources.Catalogue,now.AddDays(-35),()=>now,_=>0);
            Check(!speech.TryWelcome());Check(speech.WelcomeWait is null);speech.SetAvailable(true);
            now+=TimeSpan.FromSeconds(1);Check(!speech.TryWelcome());speech.SetAvailable(false);now+=TimeSpan.FromDays(1);
            speech.SetAvailable(true);now+=TimeSpan.FromSeconds(1.5);Check(speech.TryWelcome());Check(speech.PendingWelcome is null);
            var text=speech.Text;Check(!speech.TryThought(CharacterState.Idle));Equal(text,speech.Text);
            now+=TimeSpan.FromSeconds(5);Check(!speech.TryWelcome());Check(speech.WelcomeWait is null);Check(speech.TryThought(CharacterState.Idle));
        });
        Test("welcome defers to an active thought and absent dialogue does not start a retry timer",()=>
        {
            var now=DateTimeOffset.UtcNow;var speech=new SpeechBubbleService(DialogueResources.Catalogue,now.AddDays(-1),()=>now,_=>0);speech.SetAvailable(true);
            Check(speech.TryThought(CharacterState.Idle));now+=TimeSpan.FromSeconds(1.5);Check(!speech.TryWelcome());Equal(TimeSpan.FromSeconds(3.5),speech.WelcomeWait!.Value);
            now+=TimeSpan.FromSeconds(3.5);Check(speech.TryWelcome());
            var missing=new SpeechBubbleService(new(),now.AddDays(-1),()=>now);missing.SetAvailable(true);Check(missing.WelcomeWait is null);Check(!missing.TryWelcome());
        });
        Test("click gesture distinguishes completed clicks movement cancellation and away-and-back drags",()=>
        {
            var gesture=new ClickGesture(4,4);Check(!gesture.End(0,0));gesture.Begin(20,20);Check(gesture.End(22,23));
            gesture.Begin(20,20);Check(gesture.Move(24,20));Check(!gesture.End(20,20));
            gesture.Begin(20,20);Check(!gesture.End(20,24));gesture.Begin(20,20);gesture.Cancel();Check(!gesture.End(20,20));
        });
        WithTemp(root=>Test("last seen captures old UTC before ordinary saves and reset cannot resurrect player data",()=>
        {
            var directory=Path.Combine(root,"TyperMan");var store=new PersistenceService(directory);var now=DateTimeOffset.UtcNow;
            using(var first=new MainViewModel(store,()=>now))
            {
                Check(first.Speech.PendingWelcome is null);Equal(now,first.Game.LastSeenUtc!.Value);
                now+=TimeSpan.FromHours(2);first.MarkDirty();first.Flush();Equal(now,store.Load("gameplay.json",()=>new GameplayState()).LastSeenUtc!.Value);
                now+=TimeSpan.FromHours(1);
            }
            Equal(now,store.Load("gameplay.json",()=>new GameplayState()).LastSeenUtc!.Value);
            now+=TimeSpan.FromDays(8);
            using(var next=new MainViewModel(store,()=>now))
            {
                Equal("OneWeek",next.Speech.PendingWelcome);var before=next.Game.LastSeenUtc;
                next.Speech.SetAvailable(true);Check(next.Speech.TestWelcome());Equal(before,next.Game.LastSeenUtc);
                next.FactoryReset();Check(!Directory.Exists(directory));
            }
            Check(!Directory.Exists(directory));Check(File.Exists("src/TyperMan/Assets/Generated/Dialogue/catalogue.json"));
            using var fresh=new MainViewModel(store,()=>now);Check(fresh.Speech.PendingWelcome is null);Equal(0L,fresh.Game.LifetimeLettersReceived);
        }));
        WithTemp(root=>Test("legacy saves initialise last seen without inventing absence",()=>
        {
            var store=new PersistenceService(root);store.Save("gameplay.json",new GameplayState {FirstOpenedAt=DateTimeOffset.UtcNow.AddYears(-1),LifetimeWordCount=123});
            using var model=new MainViewModel(store);Check(model.Speech.PendingWelcome is null);Check(model.Game.LastSeenUtc.HasValue);Equal(123L,model.Game.LifetimeWordCount);
        }));
        WithTemp(root=>Test("dialogue import is incremental validates strict UTF8 and preserves output on error",()=>
        {
            var folder=Path.Combine(root,"Dialogue/Thoughts/Idle");Directory.CreateDirectory(folder);var file=Path.Combine(folder,"001.txt");File.WriteAllText(file,"Hello, writer!");
            var output=Path.Combine(root,"generated");var stage=Path.Combine(root,"stage");var report=new ImportReport();DialogueImporter.Import(root,output,output,report,false,false);
            Equal(0,report.Errors.Count);Equal("Processed",report.Animations.Single().Status);var saved=File.ReadAllText(Path.Combine(output,"Dialogue/catalogue.json"));
            report=new();DialogueImporter.Import(root,stage,output,report,false,false);Equal("Unchanged",report.Animations.Single().Status);Check(!Directory.Exists(stage));
            File.WriteAllText(file,"New greeting.");report=new();DialogueImporter.Import(root,stage,output,report,false,true);Equal("Validated",report.Animations.Single().Status);Check(!Directory.Exists(stage));
            File.WriteAllBytes(file,[0xff,0xff]);report=new();DialogueImporter.Import(root,stage,output,report,false,false);Equal(1,report.Errors.Count);Equal(saved,File.ReadAllText(Path.Combine(output,"Dialogue/catalogue.json")));
            File.WriteAllText(file,"");report=new();DialogueImporter.Import(root,stage,output,report,false,true);Equal(1,report.Errors.Count);
        }));
    }
    private static void PersonalityDesktopTests()
    {
        WithTemp(root=>Test("closed mailbox retains readable grey letters and unusual developer command saves and closes menu",()=>
        {
            var now=DateTimeOffset.UtcNow;var store=new PersistenceService(root);using var model=new MainViewModel(store,()=>now);
            model.CreateBook("The Fern Post",BookGenre.Fantasy);model.CompleteBookCommand.Execute(null);int closes=0;model.MenuCloseRequested+=()=>closes++;
            Check(model.ReceiveUnusualCommand.CanExecute(null));model.ReceiveUnusualCommand.Execute(null);Equal(1,closes);Check(!model.ReceiveUnusualCommand.CanExecute(null));
            var letter=model.Game.Inbox.Single();Equal("Unusual",letter.LetterType);Check(model.HasUnreadLetters);Equal("1",model.LifetimeLettersText);
            Equal(letter.Body,store.Load("gameplay.json",()=>new GameplayState()).Inbox.Single().Body);model.Editorial.Open(letter.LetterId);Check(!model.HasUnreadLetters);
            var readAt=letter.FirstReadAt;var deleteAt=letter.DeleteAt;var view=new LettersView {DataContext=model};
            var window=new Window {Content=view,Width=320,Height=280,ShowActivated=false,WindowStyle=WindowStyle.None};window.Show();Pump();
            try
            {
                var mailbox=(Button)view.FindName("MailboxButton");Equal(LetterResources.Mailbox(false),((Image)view.FindName("MailboxImage")).Source);
                mailbox.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();Equal(Visibility.Visible,((Border)view.FindName("InboxPanel")).Visibility);
                Equal(Visibility.Collapsed,((TextBlock)view.FindName("Empty")).Visibility);var subjects=(ItemsControl)view.FindName("Subjects");Equal(1,subjects.Items.Count);
                var item=(ContentPresenter)subjects.ItemContainerGenerator.ContainerFromIndex(0);item.ApplyTemplate();var button=(Button)VisualTreeHelper.GetChild(item,0);
                Equal(Colors.Gray,((SolidColorBrush)((TextBlock)button.Content).Foreground).Color);
                now+=TimeSpan.FromHours(1);button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();Equal(Visibility.Visible,((Border)view.FindName("Reader")).Visibility);
                Equal(readAt,letter.FirstReadAt);Equal(deleteAt,letter.DeleteAt);Check(model.ReceiveUnusualCommand.CanExecute(null));
            }
            finally{window.Close();}
        }));
        WithTemp(root=>Test("speech overlay stays within widget preserves layout and fades with no animation or counting effects",()=>
        {
            using var model=new MainViewModel(new PersistenceService(root));model.Settings.HasAcceptedTrackingNotice=true;model.CompleteFirstLaunch();model.CreateBook("Speech",BookGenre.Fantasy);
            var home=new HomeView {DataContext=model};var window=new Window {Content=home,Width=320,Height=280,ShowActivated=false,WindowStyle=WindowStyle.None};window.Show();Pump();
            try
            {
                var character=(Image)home.FindName("Character");var bubble=(StackPanel)home.FindName("SpeechBubble");var layer=(Canvas)home.FindName("SpeechLayer");
                var before=character.TranslatePoint(new Point(),home);var words=model.Game.LifetimeWordCount;var state=model.CharacterState;
                var cap=character.TranslatePoint(new Point(character.ActualWidth*.59,character.ActualHeight*.43),home);Check(home.IsQuillAt(cap));
                Check(!home.IsQuillAt(character.TranslatePoint(new Point(character.ActualWidth*.1,character.ActualHeight*.9),home)));
                model.IsPinned=true;home.QuillClicked();Check(model.Speech.Text is null);model.IsPinned=false;home.QuillClicked();Pump();
                Equal(Visibility.Visible,bubble.Visibility);Check(!bubble.IsHitTestVisible);Equal(state,model.CharacterState);Equal(words,model.Game.LifetimeWordCount);
                Equal(before,character.TranslatePoint(new Point(),home));Check(Canvas.GetLeft(bubble)>=0 && Canvas.GetTop(bubble)>=0);
                Check(Canvas.GetLeft(bubble)+bubble.ActualWidth<=layer.ActualWidth+1);Check(Canvas.GetTop(bubble)+bubble.ActualHeight<before.Y+character.ActualHeight);
                var bitmap=new RenderTargetBitmap(640,560,192,192,PixelFormats.Pbgra32);bitmap.Render(home);
                Directory.CreateDirectory(".tools/previews");FrameProcessor.SavePng(bitmap,".tools/previews/personality.png");
                PumpFor(TimeSpan.FromMilliseconds(4600));Equal(Visibility.Collapsed,bubble.Visibility);Check(model.Speech.Text is null);
            }
            finally{window.Close();}
        }));
        WithTemp(root=>Test("welcome presenter defers hidden scenes and modal windows then shows once even when pinned",()=>
        {
            var store=new PersistenceService(root);store.Save("gameplay.json",new GameplayState {FirstOpenedAt=DateTimeOffset.Now.AddDays(-5),LastSeenUtc=DateTimeOffset.UtcNow.AddDays(-3),HasCompletedFirstLaunch=true});
            store.Save("settings.json",new AppSettings {HasAcceptedTrackingNotice=true,IsPinned=true});
            using var model=new MainViewModel(store);model.IsLibrary=true;
            var home=new HomeView {DataContext=model};var window=new Window {Content=home,Width=320,Height=280,ShowActivated=false,WindowStyle=WindowStyle.None};window.Show();Pump();
            try
            {
                Check(model.Speech.WelcomeWait is null);model.SetDialogOpen(true);model.IsLibrary=false;Pump();Check(model.Speech.WelcomeWait is null);
                model.SetDialogOpen(false);PumpFor(TimeSpan.FromMilliseconds(1700));Check(model.Speech.Text is not null);Check(model.Speech.PendingWelcome is null);
                var bubble=(StackPanel)home.FindName("SpeechBubble");Equal(Visibility.Visible,bubble.Visibility);
                var text=model.Speech.Text;home.QuillClicked();Equal(text,model.Speech.Text);model.IsAchievements=true;Pump();Equal(Visibility.Collapsed,bubble.Visibility);
                model.IsAchievements=false;Pump();Check(model.Speech.WelcomeWait is null);
            }
            finally{window.Close();}
        }));
    }
    private static void PumpFor(TimeSpan duration)
    {
        var frame=new DispatcherFrame();var stop=new DispatcherTimer {Interval=duration};
        stop.Tick+=(_,_)=>{stop.Stop();frame.Continue=false;};stop.Start();Dispatcher.PushFrame(frame);
    }
}

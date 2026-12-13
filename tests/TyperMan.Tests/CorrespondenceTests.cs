using System.IO;
using System.Text.Json;
using TyperMan.Core;
using TyperMan.ArtworkImporter;
namespace TyperMan.Tests;
internal static partial class Program
{
    private static LetterCatalogue CorrespondenceCatalogue()=>JsonSerializer.Deserialize<LetterCatalogue>(File.ReadAllText(Path.Combine(Environment.CurrentDirectory,"src/TyperMan/Assets/Generated/Letters/catalogue.json")))!;
    private static void CorrespondenceTests()
    {
        Test("all placeholder values and single-pass title safety use the associated book",()=>
        {
            var c=CorrespondenceCatalogue();c.Pools["EditorialAcceptance"]["MainParagraphs"]=[string.Join("|",LetterContentService.Tokens.Select(t=>"{"+t+"}"))];
            var now=new DateTimeOffset(2026,6,10,0,0,0,TimeSpan.Zero);var game=LibraryFixture(2);game.LifetimeWordCount=123456;game.FirstOpenedAt=now.AddDays(-7);
            var m=new Manuscript{Title="Literal {Date} <tag>",BookGenre=BookGenre.ScienceFiction,CompletedGoalWordCount=12345};
            var l=new LetterContentService(c,()=>0).Compose(m,game,now,false);
            Check(l.Body.Contains("Literal {Date} <tag>|Science fiction|12,345|2|123,456|7|"+c.Pools["EditorialAcceptance"]["Names"][0]+"|10/06/2026"));
        });
        Test("style weights and anti-repetition operate within a single complete pool",()=>
        {
            var c=CorrespondenceCatalogue();c.Genres["Fantasy"]=new(){["MedievalCorrespondent"]=0,["MysticalEnthusiast"]=3,["WhimsicalStoryteller"]=1};
            var game=new GameplayState();var m=new Manuscript{BookGenre=BookGenre.Fantasy};
            var content=new LetterContentService(c,()=>0);var a=content.Compose(m,game,DateTimeOffset.UtcNow,true);var b=content.Compose(m,game,DateTimeOffset.UtcNow,true);
            Equal("MysticalEnthusiast",a.WritingStyle);Check(a.Body!=b.Body);Equal(1,game.LastLetterParagraphs.Count);
            Equal("WhimsicalStoryteller",new LetterContentService(c,()=>0.99).Compose(m,game,DateTimeOffset.UtcNow,true).WritingStyle);
        });
        WithTemp(root=>Test("fan developer commands save ordinary mail close menu and reset with player data",()=>
        {
            var directory=Path.Combine(root,"TyperMan");var store=new PersistenceService(directory);
            using(var model=new TyperMan.ViewModels.MainViewModel(store))
            {
                Check(!model.ReceiveFanCommand.CanExecute(null));model.CreateBook("Fan command",BookGenre.Adventure);model.CompleteBookCommand.Execute(null);
                int closes=0;model.MenuCloseRequested+=()=>closes++;
                model.ReceiveFanCommand.Execute(null);
                Check(model.HasUnreadLetters);
                var received=model.Game.Inbox.Single();
                Equal(received.ReceivedAt.AddHours(18),model.Game.NextFanMailAt!.Value);
                var delivered=store.Load("gameplay.json",()=>new GameplayState());
                Equal(received.LetterId,delivered.Inbox.Single().LetterId);Equal(1L,delivered.LifetimeLettersReceived);
                model.AccelerateFanCommand.Execute(null);
                Equal(2,closes);Equal(1,model.Game.Inbox.Count);Check(model.Game.NextFanMailAt<=DateTimeOffset.UtcNow.AddSeconds(30));
                var letter=model.Game.Inbox.Single();model.Editorial.Open(letter.LetterId);model.ExpireReadCommand.Execute(null);
                Equal(0,model.Game.Inbox.Count);Equal(1L,model.Game.LifetimeLettersReceived);
                var saved=store.Load("gameplay.json",()=>new GameplayState());Equal(1L,saved.LifetimeLettersReceived);Check(saved.NextFanMailAt.HasValue);
                model.FactoryReset();Check(!Directory.Exists(directory));
            }
            Check(File.Exists("src/TyperMan/Assets/Generated/Letters/catalogue.json"));
        }));
        WithTemp(root=>Test("template validation reports unknown tokens invalid UTF8 duplicates and empty files",()=>
        {
            string source=Path.Combine(root,"LetterTemplates");Directory.CreateDirectory(source);var c=CorrespondenceCatalogue();
            File.WriteAllText(Path.Combine(source,"letter-config.json"),JsonSerializer.Serialize(c));
            foreach(var pool in c.Pools)foreach(var component in pool.Value)
            {
                string folder=Path.Combine(source,pool.Key,component.Key);Directory.CreateDirectory(folder);
                for(int i=0;i<component.Value.Length;i++)File.WriteAllText(Path.Combine(folder,i+".txt"),component.Value[i]);
            }
            string bad=Path.Combine(source,"FanMail/Fantasy/MedievalCorrespondent/Greetings/0.txt");File.WriteAllText(bad,"Dear {Unknown},");
            File.WriteAllBytes(Path.Combine(source,"FanMail/ScienceFiction/RoboticCorrespondent/Names/0.txt"),[0xFF,0xFF]);
            File.WriteAllText(Path.Combine(source,"FanMail/Drama/PhilosophicalReader/Subjects/0.txt"),"");
            var duplicate=Path.Combine(source,"FanMail/Mystery/AnalyticalReader/Names");File.Copy(Path.Combine(duplicate,"0.txt"),Path.Combine(duplicate,"extra.txt"));
            var report=new ImportReport();LetterTemplateImporter.Import(root,Path.Combine(root,"stage"),Path.Combine(root,"generated"),report,false,true);
            Equal(0,report.Errors.Count);var warnings=string.Join("\n",report.Animations.Single().Warnings);Check(warnings.Contains("Unsupported placeholder") && warnings.Contains("Duplicate component") && warnings.Contains("Empty template"));
            Check(!Directory.Exists(Path.Combine(root,"generated")));
        }));
        Test("catalogue has 1200 components including six complete unusual categories",()=>
        {
            var c=CorrespondenceCatalogue();Equal(7,c.Genres.Count);Equal(28,c.Pools.Count);Equal(1200,c.Pools.Values.Sum(p=>p.Values.Sum(a=>a.Length)));
            Equal(252,c.Pools.Where(p=>p.Key.StartsWith("Unusual/")).Sum(p=>p.Value.Values.Sum(a=>a.Length)));
            foreach(var pool in c.Pools.Values)foreach(var entries in pool.Values){Equal(6,entries.Length);Equal(6,entries.Distinct().Count());Check(entries.All(s=>!string.IsNullOrWhiteSpace(s)));}
            var content=new LetterContentService(c,()=>0);foreach(var genre in Enum.GetValues<BookGenre>()){Check(content.HasFan(genre));var m=new Manuscript {Title="A {SenderName} <book>",BookGenre=genre};var l=content.Compose(m,new(),DateTimeOffset.UtcNow,true);Equal(genre,l.Genre!.Value);Check(l.Body.Contains(m.Title));Check(!l.Body.Contains("{BookTitle}"));Check(l.WritingStyle==c.Genres[genre.ToString()].First().Key);}
        });
        Test("poetry keeps stanzas and editorial uses genre signoffs and enclosed copy",()=>
        {
            var c=CorrespondenceCatalogue();c.Genres["Poetry"]=new(){["RhymingVerse"]=1};var content=new LetterContentService(c,()=>0);var game=new GameplayState();var m=new Manuscript{Title="Rain",BookGenre=BookGenre.Poetry};
            var poem=content.Compose(m,game,DateTimeOffset.UtcNow,true);Check(poem.Body.Contains("\nI found"));Check(poem.Body.Contains("\n\n"));
            var acceptance=content.Compose(m,game,DateTimeOffset.UtcNow,false);Check(acceptance.Body.Contains("accept") && acceptance.Body.Contains("author's copy") && acceptance.Body.Contains("enclosed",StringComparison.OrdinalIgnoreCase));Check(acceptance.Body.Contains(c.Pools["EditorialAcceptance"]["GenreSignOffs/Poetry"][0]));
            var fallback=new LetterContentService().Compose(m,game,DateTimeOffset.UtcNow,false);Check(fallback.Body.Contains("author's copy") && fallback.Body.Contains("accept"));
        });
        Test("fan mail starts at first publication and catches up to capacity only",()=>
        {
            var now=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);var game=new GameplayState();int publishes=0;
            var editor=new EditorialService(game,new(game),_=>{publishes++;return true;},()=>{},()=>now,new(CorrespondenceCatalogue(),()=>0));
            editor.Check();Check(editor.NextDeadline is null && !editor.CanReceiveFan);
            var m=new Manuscript {Title="Published",Status=ManuscriptStatus.Published,PublishedAt=now,PublicationSequenceNumber=1,BookGenre=BookGenre.Fantasy};game.Manuscripts.Add(m);editor.Check();Equal(now.AddHours(18),game.NextFanMailAt!.Value);
            now=now.AddHours(18).AddTicks(-1);editor.Check();Equal(0,game.Inbox.Count);now=now.AddTicks(1);editor.Check();Equal(1,game.Inbox.Count);
            now=now.AddYears(5);editor.Check();Equal(3,game.Inbox.Count);Equal(3L,game.LifetimeLettersReceived);Check(game.NextFanMailAt is null);editor.ReceiveFan();Equal(3,game.Inbox.Count);
            var read=game.Inbox[0];editor.Open(read.LetterId);Equal(0,publishes);Check(editor.CanReceiveFan);editor.ExpireRead();Equal(2,game.Inbox.Count);Equal(now.AddHours(18),game.NextFanMailAt!.Value);Equal(3L,game.LifetimeLettersReceived);
            editor.Check();Equal(2,game.Inbox.Count);now=now.AddHours(18);editor.Check();Equal(3,game.Inbox.Count);Equal(4L,game.LifetimeLettersReceived);
        });
        Test("fan selection uses only displayed slots and immutable persistent content",()=>
        {
            var game=LibraryFixture(25);var now=DateTimeOffset.UtcNow;foreach(var m in game.Manuscripts)m.BookGenre=BookGenre.Mystery;
            var editor=new EditorialService(game,new(game),_=>throw new Exception("Fan published"),()=>{},()=>now,new(CorrespondenceCatalogue(),()=>0));editor.ReceiveFan();
            var l=game.Inbox.Single();Check(PublicationCatalog.Visible(game.Manuscripts,LibraryLayoutConfig.Default.Capacity).Values.Any(m=>m.Id==l.AssociatedManuscriptId));
            string body=l.Body;var saved=JsonSerializer.Serialize(game);var restored=JsonSerializer.Deserialize<GameplayState>(saved)!;restored.Normalize();
            new EditorialService(restored,new(restored),_=>false,()=>{},()=>now,new()).Check();Equal(body,restored.Inbox.Single().Body);Equal(1L,restored.LifetimeLettersReceived);
            var read=restored.Inbox.Single();Check(read.BookTitle.Length>0 && read.SenderName.Length>0 && read.WritingStyle.Length>0);
        });
        Test("full fan capacity cannot block acceptance and developer deadlines do not restart",()=>
        {
            var now=DateTimeOffset.UtcNow;var game=LibraryFixture(1);game.Manuscripts[0].PublishedAt=now;
            var editor=new EditorialService(game,new(game),_=>false,()=>{},()=>now,new(CorrespondenceCatalogue(),()=>0));editor.Check();editor.AccelerateFan();var deadline=game.NextFanMailAt;Equal(now.AddSeconds(30),deadline!.Value);
            now=now.AddSeconds(20);editor.AccelerateFan();Equal(deadline,game.NextFanMailAt);editor.Check();Equal(0,game.Inbox.Count);now=now.AddSeconds(10);editor.Check();Equal(1,game.Inbox.Count);
            editor.ReceiveFan();editor.ReceiveFan();var progress=new ManuscriptProgressionService(game,()=>now);var book=progress.Create("Editor",BookGenre.Poetry);progress.CompleteActiveManuscript();book.EditorialResponseAt=now;editor.Check();Equal(4,game.Inbox.Count);Equal(4L,game.LifetimeLettersReceived);Equal(ManuscriptStatus.Accepted,book.Status);
            editor.ExpireRead();Equal(4,game.Inbox.Count);
        });
        WithTemp(root=>Test("template importer excludes incomplete styles and rejects invalid weights",()=>
        {
            var source=Path.Combine(root,"LetterTemplates");Directory.CreateDirectory(source);var c=CorrespondenceCatalogue();
            File.WriteAllText(Path.Combine(source,"letter-config.json"),JsonSerializer.Serialize(c));var report=new ImportReport();LetterTemplateImporter.Import(root,Path.Combine(root,"staged"),Path.Combine(root,"generated"),report,false,false);
            Equal(0,report.Errors.Count);Check(report.Animations.Single().Warnings.Count>0);var imported=JsonSerializer.Deserialize<LetterCatalogue>(File.ReadAllText(Path.Combine(root,"staged/Letters/catalogue.json")))!;Equal(0,imported.Pools.Count);
            c.Genres["Fantasy"]["MedievalCorrespondent"]=-1;File.WriteAllText(Path.Combine(source,"letter-config.json"),JsonSerializer.Serialize(c));report=new();LetterTemplateImporter.Import(root,Path.Combine(root,"staged"),Path.Combine(root,"generated"),report,false,true);Equal(1,report.Errors.Count);
        }));
    }
}

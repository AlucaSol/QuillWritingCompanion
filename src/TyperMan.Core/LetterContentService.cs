using System.Globalization;
using System.Text.RegularExpressions;
namespace TyperMan.Core;
public sealed class LetterCatalogue
{
    public double UnusualProbability {get;set;}=0.1;
    public double FanMailIntervalHours {get;set;}=18;
    public int MaximumFanMailLetters {get;set;}=3;
    public Dictionary<string,Dictionary<string,string[]>> Pools {get;set;}=[];
    public Dictionary<string,Dictionary<string,double>> Genres {get;set;}=[];
}
public sealed class LetterContentService
{
    public static readonly string[] Components=["Subjects","Greetings","Openings","MainParagraphs","Closings","SignOffs","Names"];
    public static readonly string[] Tokens=["BookTitle","Genre","WordCount","TotalBooksPublished","TotalWordsWritten","DaysSinceFirstLaunch","SenderName","Date"];
    private readonly LetterCatalogue _catalogue;
    private readonly Func<double> _random;
    private readonly string[]? _legacy;
    public LetterContentService(IEnumerable<string>? acceptance=null) { _catalogue=new();_random=Random.Shared.NextDouble;_legacy=acceptance?.ToArray(); }
    public LetterContentService(LetterCatalogue catalogue,Func<double>? random=null){_catalogue=catalogue;_random=random??Random.Shared.NextDouble;}
    public TimeSpan Interval=>TimeSpan.FromHours(_catalogue.FanMailIntervalHours);
    public int Capacity=>_catalogue.MaximumFanMailLetters;
    public bool HasUnusual=>_catalogue.Pools.Keys.Any(k=>k.StartsWith("Unusual/"));
    public double UnusualProbability=>_catalogue.UnusualProbability;
    public bool HasFan(BookGenre genre)=>Styles(genre).Any();
    private IEnumerable<KeyValuePair<string,double>> Styles(BookGenre genre)=>_catalogue.Genres.GetValueOrDefault(genre.ToString(),[]).Where(p=>p.Value>0 && _catalogue.Pools.ContainsKey("FanMail/"+genre+"/"+p.Key));
    private string Pick(string[] values)=>values[Math.Min(values.Length-1,(int)(_random()*values.Length))];
    public Letter Compose(Manuscript book,GameplayState game,DateTimeOffset now,bool fan,bool unusual=false)
    {
        string pool="EditorialAcceptance",style="";
        if(unusual){pool=Pick(_catalogue.Pools.Keys.Where(k=>k.StartsWith("Unusual/")).ToArray());style=pool.Split('/')[1];}
        else if(fan){var styles=Styles(book.BookGenre).ToArray();var roll=_random()*styles.Sum(p=>p.Value);style=styles.Last().Key;foreach(var p in styles){roll-=p.Value;if(roll<0){style=p.Key;break;}}pool="FanMail/"+book.BookGenre+"/"+style;}
        string subject,body,name;
        if(_catalogue.Pools.TryGetValue(pool,out var parts))
        {
            name=Pick(parts["Names"]);
            string main=Pick(parts["MainParagraphs"]);
            // One bounded last-paragraph entry per pool, persisted with the received letter.
            if(parts["MainParagraphs"].Length>1 && game.LastLetterParagraphs.GetValueOrDefault(pool)==main)
                main=Pick(parts["MainParagraphs"].Where(s=>s!=main).ToArray());
            game.LastLetterParagraphs[pool]=main;
            subject=Pick(parts["Subjects"]);
            body=fan?string.Join("\n\n",Pick(parts["Greetings"]),Pick(parts["Openings"]),main,Pick(parts["Closings"]),Pick(parts["SignOffs"]),name):
                string.Join("\n\n",Pick(parts["Greetings"]),main,Pick(parts["GenreSignOffs/"+book.BookGenre]),name,"Editor");
        }
        else {name="Edmund Bramblewick";subject="A letter from your editor";body=_legacy is {Length:>0}?Pick(_legacy):"Dear author,\n\nWe enjoyed reading {BookTitle} and are delighted to accept your manuscript for publication. Your author's copy of the completed book is enclosed.\n\nWith warm wishes,\n\n{SenderName}\nEditor";}
        var culture=CultureInfo.GetCultureInfo("en-AU");
        var values=new Dictionary<string,string>{["BookTitle"]=book.Title,["Title"]=book.Title,["Genre"]=GameplayConfig.DisplayName(book.BookGenre),["WordCount"]=book.EffectiveWordCount.ToString("N0",culture),["TotalBooksPublished"]=game.Manuscripts.Count(m=>m.Status==ManuscriptStatus.Published).ToString(culture),["TotalWordsWritten"]=game.LifetimeWordCount.ToString("N0",culture),["DaysSinceFirstLaunch"]=Math.Max(0,(int)(now-(game.FirstOpenedAt??now)).TotalDays).ToString(culture),["SenderName"]=name,["Date"]=now.ToString("dd/MM/yyyy",culture)};
        // Single pass: replacement values (including titles containing braces) are never interpreted.
        string Render(string text)=>Regex.Replace(text,@"\{([^{}]+)\}",m=>values.GetValueOrDefault(m.Groups[1].Value,""));
        return new(){LetterType=unusual?"Unusual":fan?"FanMail":"EditorialAcceptance",AssociatedManuscriptId=book.Id,BookTitle=book.Title,Genre=book.BookGenre,WritingStyle=style,SenderName=Render(name),Subject=Render(subject),Body=Render(body),ReceivedAt=now};
    }
}

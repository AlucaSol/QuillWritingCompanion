using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TyperMan.Core;
namespace TyperMan.ArtworkImporter;
public static class LetterTemplateImporter
{
    public static void Import(string root,string staged,string generated,ImportReport report,bool rebuild,bool validate)
    {
        string source=Path.Combine(root,"LetterTemplates");if(!Directory.Exists(source))return;
        var item=new AnimationReport {Animation="LetterTemplates",Status="Unchanged"};report.Animations.Add(item);
        try
        {
            var options=new JsonSerializerOptions {PropertyNameCaseInsensitive=true};
            var catalogue=JsonSerializer.Deserialize<LetterCatalogue>(File.ReadAllText(Path.Combine(source,"letter-config.json")),options)
                ??throw new InvalidDataException("Letter configuration is empty.");
            if(catalogue.Genres is null)throw new InvalidDataException("Missing genre configuration.");
            if(!double.IsFinite(catalogue.FanMailIntervalHours) || catalogue.FanMailIntervalHours<=0 || catalogue.FanMailIntervalHours>87600 || catalogue.MaximumFanMailLetters is <1 or >100)throw new InvalidDataException("Invalid fan mail interval or capacity.");
            if(!double.IsFinite(catalogue.UnusualProbability) || catalogue.UnusualProbability<0 || catalogue.UnusualProbability>1)throw new InvalidDataException("Invalid unusual correspondence probability.");
            catalogue.Pools=[];
            string[] Read(string folder)
            {
                if(!Directory.Exists(folder))throw new InvalidDataException("Missing directory: "+folder);
                var files=Directory.GetFiles(folder,"*.txt").Order(StringComparer.Ordinal).ToArray();if(files.Length==0)throw new InvalidDataException("No templates: "+folder);
                var values=new List<string>();
                foreach(var file in files)
                {
                    for(var path=new FileInfo(file) as FileSystemInfo;path is not null;path=path is FileInfo f?f.Directory:(path as DirectoryInfo)?.Parent)
                    {if((path.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Linked templates are not supported.");if(path.FullName==source)break;}
                    var text=new UTF8Encoding(false,true).GetString(File.ReadAllBytes(file)).Trim('\uFEFF',' ','\r','\n','\t');
                    if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("Empty template: "+file);
                    if(Regex.Matches(text,@"\{([^{}]+)\}").Any(m=>!LetterContentService.Tokens.Contains(m.Groups[1].Value)))throw new InvalidDataException("Unsupported placeholder: "+file);
                    if(values.Contains(text))item.Warnings.Add("Duplicate component excluded: "+file);else values.Add(text);
                }
                return values.ToArray();
            }
            try
            {
                var parts=new Dictionary<string,string[]>();
                foreach(var name in new[]{"Subjects","Greetings","MainParagraphs","Names"})parts[name]=Read(Path.Combine(source,"EditorialAcceptance",name));
                foreach(var genre in Enum.GetNames<BookGenre>())parts["GenreSignOffs/"+genre]=Read(Path.Combine(source,"EditorialAcceptance","GenreSignOffs",genre));
                catalogue.Pools["EditorialAcceptance"]=parts;
            }
            catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException){item.Warnings.Add("Editorial fallback will be used: "+e.Message);}
            foreach(var genre in Enum.GetNames<BookGenre>())
            {
                if(!catalogue.Genres.TryGetValue(genre,out var styles)){item.Warnings.Add("Missing genre: "+genre);continue;}
                if(styles is null)throw new InvalidDataException("Missing style weights: "+genre);
                if(!double.IsFinite(styles.Values.Sum()))throw new InvalidDataException("Style weights overflow: "+genre);
                foreach(var style in styles.ToArray())
                {
                    if(!double.IsFinite(style.Value) || style.Value<0)throw new InvalidDataException("Invalid style weight: "+style.Key);
                    if(style.Value==0)continue;
                    if(style.Key.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || style.Key.Contains(".."))throw new InvalidDataException("Invalid style identifier.");
                    var pool="FanMail/"+genre+"/"+style.Key;
                    try {catalogue.Pools[pool]=LetterContentService.Components.ToDictionary(c=>c,c=>Read(Path.Combine(source,pool,c)));}
                    catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException){item.Warnings.Add(pool+" excluded: "+e.Message);}
                }
                if(!catalogue.Pools.Keys.Any(k=>k.StartsWith("FanMail/"+genre+"/")))item.Warnings.Add("No usable fan mail for "+genre);
            }
            string unusualRoot=Path.Combine(source,"Unusual");
            if(Directory.Exists(unusualRoot))foreach(var folder in Directory.GetDirectories(unusualRoot).Order(StringComparer.Ordinal))
            {
                string pool="Unusual/"+Path.GetFileName(folder);
                try {catalogue.Pools[pool]=LetterContentService.Components.ToDictionary(c=>c,c=>Read(Path.Combine(folder,c)));}
                catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException){item.Warnings.Add(pool+" excluded: "+e.Message);}
            }
            string json=JsonSerializer.Serialize(catalogue,new JsonSerializerOptions {WriteIndented=true});
            string relative=Path.Combine("Letters","catalogue.json"),old=Path.Combine(generated,relative);
            if(!validate && !rebuild && File.Exists(old) && File.ReadAllText(old)==json)return;
            if(!validate){var target=Path.Combine(staged,relative);Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.WriteAllText(target,json);}
            item.Status=validate?"Validated":"Processed";
        }
        catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException or JsonException){report.Errors.Add("LetterTemplates: "+e.Message);item.Status="Failed";}
    }
}

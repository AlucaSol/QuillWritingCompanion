using System.Text;
using System.Text.Json;
using TyperMan.Core;
namespace TyperMan.ArtworkImporter;
public static class DialogueImporter
{
    public static void Import(string root,string staged,string generated,ImportReport report,bool rebuild,bool validate)
    {
        var item=new AnimationReport {Animation="Dialogue",Status="Unchanged"};report.Animations.Add(item);
        try
        {
            var catalogue=new DialogueCatalogue();var source=Path.Combine(root,"Dialogue");
            var paths=Enum.GetNames<CharacterState>().Select(s=>"Thoughts/"+s).Concat(SpeechConfig.WelcomeThresholds.Select(t=>"WelcomeBack/"+t.Category));
            foreach(var relative in paths)
            {
                string folder=Path.Combine(source,relative);
                if(!Directory.Exists(folder)){item.Warnings.Add("Missing dialogue collection: "+relative);continue;}
                for(var d=new DirectoryInfo(folder);d is not null && d.FullName!=root;d=d.Parent)
                    if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Linked dialogue folders are not supported.");
                var lines=new List<string>();
                foreach(var file in Directory.GetFiles(folder,"*.txt").Order(StringComparer.Ordinal))
                {
                    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Linked dialogue files are not supported.");
                    var line=new UTF8Encoding(false,true).GetString(File.ReadAllBytes(file)).Trim('\uFEFF',' ','\t','\r','\n');
                    if(string.IsNullOrWhiteSpace(line) || line.Length>240)throw new InvalidDataException("Dialogue must contain 1–240 characters: "+file);
                    if(!lines.Contains(line))lines.Add(line);else item.Warnings.Add("Duplicate dialogue: "+file);
                }
                if(lines.Count==0)item.Warnings.Add("Empty dialogue collection: "+relative);else catalogue.Collections[relative]=lines.ToArray();
            }
            string json=JsonSerializer.Serialize(catalogue,new JsonSerializerOptions {WriteIndented=true});
            var target=Path.Combine(staged,"Dialogue","catalogue.json");var old=Path.Combine(generated,"Dialogue","catalogue.json");
            if(!validate && !rebuild && File.Exists(old) && File.ReadAllText(old)==json)return;
            if(!validate){Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.WriteAllText(target,json);}
            item.Status=validate?"Validated":"Processed";
        }
        catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException){item.Status="Failed";report.Errors.Add("Dialogue: "+e.Message);}
    }
}

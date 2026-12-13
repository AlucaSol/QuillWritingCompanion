using System.Security.Cryptography;
namespace TyperMan.ArtworkImporter;
public static class LettersImporter
{
    public static void Import(string root,string staged,string generated,ImportReport report,bool rebuild,bool validate)
    {
        string source=Path.Combine(root,"Artwork","Letters");
        var item=new AnimationReport {Animation="Letters",Status="Unchanged"};report.Animations.Add(item);
        try
        {
            var images=new[]{(Name:"closed.png",Resource:"Mailbox_Empty.png"),(Name:"open.png",Resource:"Mailbox_Mail.png")}.Select(pair => { var preferred=Path.Combine(root,"Artwork","Mailbox",pair.Name); return (File:File.Exists(preferred)?preferred:Path.Combine(source,pair.Resource),Relative:pair.Resource); }).Where(pair=>File.Exists(pair.File)).ToArray();
            if(images.Length<2)item.Warnings.Add("Mailbox artwork incomplete; replaceable WPF fallback is used for missing states.");
            var sizes=images.Select(pair=>FrameProcessor.LoadPng(pair.File)).ToArray();
            if(sizes.Length==2 && (sizes[0].PixelWidth!=sizes[1].PixelWidth || sizes[0].PixelHeight!=sizes[1].PixelHeight))throw new InvalidDataException("Mailbox image canvases must have identical dimensions.");
            var templates=Path.Combine(source,"Templates");
            var files=images;
            foreach(var entry in files)
            {
                string file=entry.File;
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked letter sources are not supported.");
                string relative=entry.Relative,target=Path.Combine(staged,"Letters",relative),old=Path.Combine(generated,"Letters",relative);
                if(!validate && !rebuild && File.Exists(old) && SHA256.HashData(File.ReadAllBytes(file)).SequenceEqual(SHA256.HashData(File.ReadAllBytes(old))))continue;
                if(file.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)) _=new System.Text.UTF8Encoding(false,true).GetString(File.ReadAllBytes(file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(file,target,true);item.Status=validate?"Validated":"Processed";
            }
        }
        catch(Exception ex)when(ex is IOException or ArgumentException or InvalidDataException){item.Status="Failed";report.Errors.Add("Letters: "+ex.Message);}
    }
}

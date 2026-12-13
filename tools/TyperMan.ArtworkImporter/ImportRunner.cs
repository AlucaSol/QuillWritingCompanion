using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TyperMan.Animation;
namespace TyperMan.ArtworkImporter;

public sealed class ImportReport
{
    public bool Success { get; set; }
    public bool ValidationOnly { get; set; }
    public List<AnimationReport> Animations { get; set; } = [];
    public List<string> Errors { get; set; } = [];
}
public sealed class AnimationReport
{
    public string Animation { get; set; } = "";
    public string Status { get; set; } = "";
    public int Frames { get; set; }
    public List<string> Warnings { get; set; } = [];
}
public sealed class ImportCacheEntry
{
    public string Fingerprint { get; set; } = "";
    public Dictionary<string,string> OutputHashes { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
}
public sealed class ImportRunner
{
    // Increment when pixel-processing semantics change.
    public const string ProcessingVersion = "TyperMan.ArtworkImporter/2-common-canvas";
    public ImportReport Run(string repository, bool rebuild = false, bool validate = false)
    {
        string root=Path.GetFullPath(repository);
        if(!File.Exists(Path.Combine(root,"src","TyperMan","TyperMan.csproj"))) throw new InvalidDataException("Repository root must contain src/TyperMan/TyperMan.csproj.");
        string cacheRoot=Path.Combine(root,".artwork-cache");
        string generated=Path.Combine(root,"src","TyperMan","Assets","Generated");
        string backup=Path.Combine(cacheRoot,"previous-generated");
        string stage=Path.Combine(cacheRoot,"stage-"+Guid.NewGuid().ToString("N"));
        var report=new ImportReport { ValidationOnly=validate };
        VerifyPath(root,cacheRoot); VerifyPath(root,generated); VerifyPath(root,Path.Combine(root,"Artwork","Character"));
        Directory.CreateDirectory(cacheRoot);
        // Exclusive import lock, independent of gameplay and the normal app.
        using var importLock=new FileStream(Path.Combine(cacheRoot,"import.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        if(!validate && Directory.Exists(backup))
        {
            if(!Directory.Exists(generated)) Directory.Move(backup,generated);
            else SafeDelete(backup,cacheRoot);
        }
        try
        {
            Directory.CreateDirectory(stage);
            var stagedAssets=Path.Combine(stage,"Generated");
            if(Directory.Exists(generated)) CopyDirectory(generated,stagedAssets); else Directory.CreateDirectory(stagedAssets);
            var manifest=Read<AnimationManifest>(Path.Combine(stagedAssets,"animations.json"))??new();
            manifest.Validate();
            var cache=Read<Dictionary<string,ImportCacheEntry>>(Path.Combine(cacheRoot,"fingerprints.json"))??[];
            var sourceRoot=Path.Combine(root,"Artwork","Character");
            var folders=Directory.Exists(sourceRoot)?Directory.GetDirectories(sourceRoot):[];
            foreach(string folder in folders) VerifyPath(root,folder);
            var configs=folders.Select(folder=>Path.Combine(folder,"import.json")).Where(File.Exists).Order(StringComparer.Ordinal).ToArray();
            var seen=new HashSet<string>();
            foreach(string path in configs)
            {
                var item=new AnimationReport { Animation=Path.GetFileName(Path.GetDirectoryName(path))!,Status="Failed" };
                report.Animations.Add(item);
                try
                {
                    var config=Read<ImportConfig>(path)??throw new InvalidDataException("Empty import configuration.");
                    config.Validate();
                    if(config.Animation!=item.Animation || !seen.Add(config.Animation)) throw new InvalidDataException("Animation must match its unique source directory.");
                    string source=Path.Combine(Path.GetDirectoryName(path)!,config.SourceFile);
                    if(!File.Exists(source))
                    {
                        if(config.Required) throw new FileNotFoundException("Required source PNG is missing: "+source);
                        item.Status="Missing optional source";
                        item.Warnings.Add("No source artwork supplied. Existing imported resources, or the runtime fallback, will be retained.");
                        if(config.Animation=="Sleeping" && !manifest.Animations.ContainsKey("Sleeping")) item.Warnings.Add("Imported sleeping artwork is missing; the existing sleeping placeholder remains in use.");
                        continue;
                    }
                    RejectLink(source); RejectLink(path);
                    string fingerprint=Fingerprint(path,source);
                    if(!validate && !rebuild && cache.TryGetValue(config.Animation,out var old) && old.Fingerprint==fingerprint
                        && manifest.Animations.TryGetValue(config.Animation,out var previous) && OutputsMatch(previous,old,generated))
                    {
                        item.Status="Unchanged"; item.Frames=previous.Frames.Count; item.Warnings.AddRange(old.Warnings); continue;
                    }
                    string target=Path.Combine(stagedAssets,"Character",config.Animation);
                    if(Directory.Exists(target)) SafeDelete(target,stagedAssets);
                    var clip=FrameProcessor.Process(config,source,target,Path.Combine(stage,"previews",config.Animation+".png"),item.Warnings,
                        Path.Combine(stage,"previews","alignment",config.Animation));
                    manifest.Animations[config.Animation]=clip; item.Frames=clip.Frames.Count; item.Status=validate?"Validated":"Processed";
                    var entry=new ImportCacheEntry { Fingerprint=fingerprint,Warnings=item.Warnings.ToList() };
                    foreach(string resource in clip.Frames.Select(f=>f.Resource).Distinct()) entry.OutputHashes[resource]=HashFile(Path.Combine(stagedAssets,resource));
                    cache[config.Animation]=entry;
                }
                catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException or OverflowException or System.Runtime.InteropServices.COMException)
                {
                    item.Status="Failed"; report.Errors.Add(item.Animation+": "+ex.Message);
                }
            }
            VerifyPath(root,Path.Combine(root,"Artwork","Library"));
            VerifyPath(root,Path.Combine(root,"Artwork","Books"));
            LibraryImporter.Import(root,stagedAssets,generated,cache,report,rebuild,validate);
            VerifyPath(root,Path.Combine(root,"Artwork","Letters"));
            VerifyPath(root,Path.Combine(root,"Artwork","Mailbox"));
            LettersImporter.Import(root,stagedAssets,generated,report,rebuild,validate);
            VerifyPath(root,Path.Combine(root,"LetterTemplates"));
            LetterTemplateImporter.Import(root,stagedAssets,generated,report,rebuild,validate);
            VerifyPath(root,Path.Combine(root,"Dialogue"));
            DialogueImporter.Import(root,stagedAssets,generated,report,rebuild,validate);
            if(configs.Length==0) report.Errors.Add("No Artwork/Character import configurations were found.");
            foreach(string state in ArtworkStates.All.Except(seen))
                report.Animations.Add(new AnimationReport { Animation=state,Status="Missing configuration",Warnings=["No import attempted; runtime fallback remains available."] });
            if(report.Errors.Count==0)
            {
                manifest.Validate();
                if(!validate)
                {
                    AlignmentPreview.Create(Path.Combine(stage,"previews"),Path.Combine(cacheRoot,"previews"));
                    Write(Path.Combine(stagedAssets,"animations.json"),manifest);
                    // Every frame is complete before touching the working resource directory.
                    bool hasChanges=!File.Exists(Path.Combine(generated,"animations.json")) || report.Animations.Any(a=>a.Status=="Processed");
                    if(hasChanges)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(generated)!);
                        if(Directory.Exists(generated)) { RejectLink(generated); Directory.Move(generated,backup); }
                        try { Directory.Move(stagedAssets,generated); }
                        catch { if(Directory.Exists(backup) && !Directory.Exists(generated)) Directory.Move(backup,generated); throw; }
                    }
                    // Metadata is a disposable acceleration cache, never required for playback.
                    try
                    {
                        Write(Path.Combine(cacheRoot,"fingerprints.json"),cache);
                        foreach(var item in report.Animations.Where(a=>a.Status=="Processed"))
                        {
                            string oldPreview=Path.Combine(cacheRoot,"previews","alignment",item.Animation);
                            if(Directory.Exists(oldPreview)) SafeDelete(oldPreview,cacheRoot);
                        }
                        if(Directory.Exists(Path.Combine(stage,"previews"))) CopyDirectory(Path.Combine(stage,"previews"),Path.Combine(cacheRoot,"previews"));
                    }
                    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { report.Animations.Add(new AnimationReport { Animation="Metadata",Status="Warning",Warnings=[ex.Message] }); }
                }
                report.Success=true;
            }
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            report.Errors.Add(ex.Message);
        }
        finally
        {
            if(Directory.Exists(stage)) SafeDelete(stage,cacheRoot);
        }
        Write(Path.Combine(cacheRoot,validate?"validation-report.json":"import-report.json"),report);
        return report;
    }
    private static bool OutputsMatch(AnimationClip clip,ImportCacheEntry cache,string generated) =>
        clip.Frames.All(f=>cache.OutputHashes.TryGetValue(f.Resource,out var hash) && File.Exists(Path.Combine(generated,f.Resource))
            && HashFile(Path.Combine(generated,f.Resource))==hash);
    private static string Fingerprint(string config,string source)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(ProcessingVersion)); hash.AppendData(File.ReadAllBytes(config));
        using var stream=File.OpenRead(source); var buffer=new byte[65536]; int count;
        while((count=stream.Read(buffer))>0) hash.AppendData(buffer,0,count);
        return Convert.ToHexString(hash.GetHashAndReset());
    }
    private static string HashFile(string path) { using var stream=File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)); }
    private static T? Read<T>(string path) => File.Exists(path)?JsonSerializer.Deserialize<T>(File.ReadAllText(path),AnimationManifest.Json):default;
    private static void Write<T>(string path,T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path+".tmp",JsonSerializer.Serialize(value,AnimationManifest.Json));
        File.Move(path+".tmp",path,true);
    }
    private static void RejectLink(string path)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException("Linked artwork directories/files are not supported: "+path);
    }
    private static void VerifyPath(string root,string path)
    {
        string full=Path.GetFullPath(path);
        if(!full.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Artwork path escaped the repository.");
        for(var current=new DirectoryInfo(full);current is not null;current=current.Parent)
        {
            if(current.Exists) RejectLink(current.FullName);
            if(string.Equals(current.FullName,root,StringComparison.OrdinalIgnoreCase)) break;
        }
    }
    private static void CopyDirectory(string source,string target)
    {
        RejectLink(source); Directory.CreateDirectory(target);
        foreach(string file in Directory.GetFiles(source)) { RejectLink(file); File.Copy(file,Path.Combine(target,Path.GetFileName(file)),true); }
        foreach(string child in Directory.GetDirectories(source)) CopyDirectory(child,Path.Combine(target,Path.GetFileName(child)));
    }
    internal static void SafeDelete(string path,string allowedRoot)
    {
        string full=Path.GetFullPath(path), root=Path.GetFullPath(allowedRoot).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase)) throw new IOException("Refusing out-of-root deletion.");
        RejectLink(full);
        foreach(string child in Directory.GetDirectories(full)) SafeDelete(child,allowedRoot);
        foreach(string file in Directory.GetFiles(full)) { RejectLink(file); File.Delete(file); }
        Directory.Delete(full);
    }
}

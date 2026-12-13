using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Animation;

namespace TyperMan.ArtworkImporter;
public static class LibraryImporter
{
    private const string Version="Library/2-persisted-book-ids";
    public static void Import(string root,string staged,string generated,Dictionary<string,ImportCacheEntry> cache,ImportReport report,bool rebuild,bool validate)
    {
        string sourceRoot=Path.Combine(root,"Artwork","Library"),shelf=Path.Combine(sourceRoot,"Bookshelf.png");
        if(!File.Exists(shelf)) return; // Existing projects without library artwork remain importable.
        var item=new AnimationReport { Animation="Library",Status="Failed" }; report.Animations.Add(item);
        try
        {
            string paper=Path.Combine(sourceRoot,"Manuscript.png");
            string booksRoot=Path.Combine(root,"Artwork","Books");
            string[] books=Directory.Exists(booksRoot)?Directory.GetFiles(booksRoot,"*.png").Order(StringComparer.Ordinal).ToArray():[];
            if(books.Length==0) books=Directory.GetFiles(sourceRoot,"Book*.png").Where(p=>!string.Equals(p,shelf,StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToArray();
            string AssetId(string path)=>Path.GetRelativePath(Path.Combine(root,"Artwork"),path).Replace('\\','/').ToLowerInvariant();
            string[] inputs=new[]{shelf}.Concat(File.Exists(paper)?[paper]:Array.Empty<string>()).Concat(books).ToArray();
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(Encoding.UTF8.GetBytes(Version));
            foreach(string file in inputs)
            {
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) throw new IOException("Linked library assets are not supported.");
                hash.AppendData(Encoding.UTF8.GetBytes(AssetId(file)));hash.AppendData(File.ReadAllBytes(file));
            }
            string fingerprint=Convert.ToHexString(hash.GetHashAndReset());
            if(!rebuild && !validate && cache.TryGetValue("Library",out var previous) && previous.Fingerprint==fingerprint &&
                previous.OutputHashes.All(p=>File.Exists(Path.Combine(generated,p.Key)) && Hash(Path.Combine(generated,p.Key))==p.Value))
            { item.Status="Unchanged";item.Frames=previous.OutputHashes.Keys.Count(k=>k.EndsWith(".png"));item.Warnings.AddRange(previous.Warnings);return; }
            string destination=Path.Combine(staged,"Library");
            if(Directory.Exists(destination)) ImportRunner.SafeDelete(destination,staged);
            Directory.CreateDirectory(destination);
            LibraryAsset Save(BitmapSource image,string filename,bool trim,string artworkId="")
            {
                var pixels=FrameProcessor.Pixels(image);int minX=image.PixelWidth,minY=image.PixelHeight,maxX=-1,maxY=-1;
                bool alpha=false;
                for(int y=0;y<image.PixelHeight;y++) for(int x=0;x<image.PixelWidth;x++)
                {byte a=pixels[(y*image.PixelWidth+x)*4+3];alpha|=a<255;if(a>0){minX=Math.Min(minX,x);minY=Math.Min(minY,y);maxX=Math.Max(maxX,x);maxY=Math.Max(maxY,y);}}
                if(maxX<0) throw new InvalidDataException("Empty library asset: "+filename);
                if(!alpha) item.Warnings.Add(filename+": no transparent pixels; inspect the supplied background.");
                // Shelf always retains its FULL canvas. Loose papers/spines trim only outer padding offline.
                BitmapSource canvas=BitmapSource.Create(image.PixelWidth,image.PixelHeight,96,96,PixelFormats.Bgra32,null,pixels,image.PixelWidth*4);
                if(trim) canvas=new CroppedBitmap(canvas,new Int32Rect(minX,minY,maxX-minX+1,maxY-minY+1));
                if(artworkId.Length>0 && Math.Max(canvas.PixelWidth,canvas.PixelHeight)>512)
                {
                    double scale=512d/Math.Max(canvas.PixelWidth,canvas.PixelHeight);
                    var visual=new DrawingVisual();RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                    using(var draw=visual.RenderOpen())draw.DrawImage(canvas,new Rect(0,0,canvas.PixelWidth*scale,canvas.PixelHeight*scale));
                    var resized=new RenderTargetBitmap((int)Math.Ceiling(canvas.PixelWidth*scale),(int)Math.Ceiling(canvas.PixelHeight*scale),96,96,PixelFormats.Pbgra32);
                    resized.Render(visual);canvas=resized;
                }
                FrameProcessor.SavePng(canvas,Path.Combine(destination,filename));
                return new(){ArtworkId=artworkId,Resource="Library/"+filename,Width=canvas.PixelWidth,Height=canvas.PixelHeight};
            }
            var source=FrameProcessor.LoadPng(shelf);
            if(source.PixelWidth!=source.PixelHeight) throw new InvalidDataException("Bookshelf canvas must be square.");
            var manifest=new LibraryAssets { Bookshelf=Save(source,"Bookshelf.png",false) };
            manifest.Manuscript=Save(File.Exists(paper)?FrameProcessor.LoadPng(paper):Legacy(false),"Manuscript.png",true);
            if(!File.Exists(paper)) item.Warnings.Add("Manuscript.png not supplied; retained existing loose-paper illustration as an offline PNG fallback.");
            if(books.Length==0)
            { manifest.Books.Add(Save(Legacy(true),"Book.png",true,"fallback/book"));item.Warnings.Add("No book PNGs supplied; retained existing book illustration as a replaceable offline PNG fallback."); }
            else foreach(string book in books)
            {
                string id=AssetId(book),name="Book_"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)))[..16]+".png";
                manifest.Books.Add(Save(FrameProcessor.LoadPng(book),name,true,id));
            }
            File.WriteAllText(Path.Combine(destination,"assets.json"),JsonSerializer.Serialize(manifest,AnimationManifest.Json));
            var entry=new ImportCacheEntry { Fingerprint=fingerprint,Warnings=item.Warnings.ToList() };
            foreach(string file in Directory.GetFiles(destination)) entry.OutputHashes["Library/"+Path.GetFileName(file)]=Hash(file);
            cache["Library"]=entry;item.Status=validate?"Validated":"Processed";item.Frames=2+manifest.Books.Count;
        }
        catch(Exception ex) when(ex is IOException or ArgumentException or InvalidDataException or NotSupportedException)
        { report.Errors.Add("Library: "+ex.Message); }
    }
    private static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    // Exact existing temporary illustrations, moved out of runtime XAML into offline resources.
    private static BitmapSource Legacy(bool book)
    {
        var visual=new DrawingVisual();
        Brush Brush(string color)=>(SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
        using(var d=visual.RenderOpen())
        {
            void Path(string? fill,string stroke,string geometry,double thickness=1)=>d.DrawGeometry(fill is null?null:Brush(fill),new Pen(Brush(stroke),thickness),Geometry.Parse(geometry));
            if(book)
            {
                d.DrawRoundedRectangle(Brush("#798B70"),new Pen(Brush("#443C37"),1),new Rect(18,4,24,49),2,2);
                d.DrawRectangle(Brush("#E8E0CA"),new Pen(Brush("#443C37"),1),new Rect(42,6,5,45));
                Path(null,"#D9D8B5","M 23,12 L 37,12 M 23,44 L 37,44 M 28,24 L 32,24 32,32 28,32 Z",2);
            }
            else
            {
                Path("#D7D0BD","#685B49","M 5,35 L 57,32 61,48 9,52 Z");
                Path("#F3EEDD","#685B49","M 3,32 L 55,36 54,46 2,41 Z");
                Path("#E6DECA","#685B49","M 10,25 L 62,28 59,40 7,36 Z");
                Path("#F3EEDD","#685B49","M 6,19 L 58,24 56,35 4,30 Z");
                Path(null,"#ACA38E","M 16,25 L 43,28 M 15,28 L 36,30");
            }
        }
        // Render the former 65x55 canvas at 4x resolution, without changing its illustration.
        visual.Transform=new ScaleTransform(4,4);
        var image=new RenderTargetBitmap(260,220,96,96,PixelFormats.Pbgra32);image.Render(visual);return image;
    }
}

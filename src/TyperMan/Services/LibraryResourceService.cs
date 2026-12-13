using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using TyperMan.Animation;
namespace TyperMan.Services;
public sealed class LibraryResourceService
{
    private static readonly Lazy<LibraryResourceService> Instance=new(()=>new());
    public static LibraryResourceService Shared=>Instance.Value;
    public LibraryAssets Assets { get; }
    private readonly Dictionary<string,BitmapSource> _images=[];
    private LibraryResourceService()
    {
        // Metadata can be read before any WPF windows or image decoders are created.
        using var stream=new System.Resources.ResourceManager("TyperMan.g",typeof(LibraryResourceService).Assembly)
            .GetStream("assets/generated/library/assets.json")
            ?? throw new IOException("Library artwork missing. Run Import Artwork and rebuild.");
        Assets=JsonSerializer.Deserialize<LibraryAssets>(stream,AnimationManifest.Json)??throw new InvalidDataException("Missing library manifest.");
        if(Assets.Books.Count==0) throw new InvalidDataException("Library requires at least one book variant.");
    }
    public LibraryAsset BookFor(TyperMan.Core.Manuscript manuscript) =>
        Assets.Books.FirstOrDefault(a=>a.ArtworkId==manuscript.BookArtworkId)
        ?? Assets.Books[TyperMan.Core.PublicationCatalog.Variant(manuscript.Id,Assets.Books.Count)];
    public BitmapSource Get(LibraryAsset asset)
    {
        if(_images.TryGetValue(asset.Resource,out var cached))return cached;
        if(!asset.Resource.StartsWith("Library/",StringComparison.Ordinal) || asset.Resource.Contains("..")) throw new InvalidDataException("Invalid library resource.");
        using var stream=Application.GetResourceStream(AnimationResourceService.ResourceUri(asset.Resource))!.Stream;
        var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();
        if(image.PixelWidth!=asset.Width || image.PixelHeight!=asset.Height)throw new InvalidDataException("Library asset dimensions differ from manifest.");
        image.Freeze();return _images[asset.Resource]=image;
    }
}

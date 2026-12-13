namespace TyperMan.Animation;

public sealed class LibraryAsset
{
    public string ArtworkId { get; set; } = "";
    public string Resource { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
}
public sealed class LibraryAssets
{
    public LibraryAsset Bookshelf { get; set; } = new();
    public LibraryAsset Manuscript { get; set; } = new();
    public List<LibraryAsset> Books { get; set; } = [];
}

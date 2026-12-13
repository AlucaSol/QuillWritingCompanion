namespace TyperMan.Core;

public sealed record ShelfGeometry(double Left, double Right, double Top, double Baseline)
{
    public double Width => Right - Left;
    public double Height => Baseline - Top;
}
public sealed record LibraryPlacement(double X, double Y, double Width, double Height);
public sealed record LibraryLayoutConfig
{
    public static LibraryLayoutConfig Default { get; } = new();
    public double ReferenceWidth { get; init; } = 1254;
    public double ReferenceHeight { get; init; } = 1254;
    public int BooksPerShelf { get; init; } = 6;
    // Ordered bottom first; the reserved upper shelf is intentionally excluded.
    public ShelfGeometry[] PublishedShelves { get; init; } = [new(330,920,900,1065), new(330,920,625,830)];
    public ShelfGeometry ReservedShelf { get; init; } = new(330,920,420,550);
    public ShelfGeometry ManuscriptRegion { get; init; } = new(550,960,85,280);
    public double MaximumBookWidth { get; init; } = 86;
    public double MaximumBookHeight { get; init; } = 150;
    public double SlotPadding { get; init; } = 6;
    public double ManuscriptCentreX { get; init; } = 755;
    public double ManuscriptBaseline { get; init; } = 280;
    public double MaximumManuscriptWidth { get; init; } = 320;
    public double MaximumManuscriptHeight { get; init; } = 170;
    public int Capacity => checked(BooksPerShelf * PublishedShelves.Length);
    public void Validate()
    {
        if(BooksPerShelf<=0 || PublishedShelves.Length==0 || Capacity>1000 ||
            !double.IsFinite(ReferenceWidth+ReferenceHeight+MaximumBookWidth+MaximumBookHeight+SlotPadding+ManuscriptCentreX+ManuscriptBaseline+MaximumManuscriptWidth+MaximumManuscriptHeight) ||
            ReferenceWidth<=0 || ReferenceHeight<=0 || MaximumBookWidth<=0 || MaximumBookHeight<=0 || SlotPadding<0 || MaximumManuscriptWidth<=0 || MaximumManuscriptHeight<=0)
            throw new ArgumentException("Invalid library layout dimensions or capacity.");
        foreach(var shelf in PublishedShelves.Append(ReservedShelf).Append(ManuscriptRegion))
            if(!double.IsFinite(shelf.Left+shelf.Right+shelf.Top+shelf.Baseline) || shelf.Left<0 || shelf.Top<0 || shelf.Right>ReferenceWidth || shelf.Baseline>ReferenceHeight || shelf.Width<=0 || shelf.Height<=0)
                throw new ArgumentException("Shelf bounds must fit the complete artwork canvas.");
        if(PublishedShelves.Any(s=>s.Width/BooksPerShelf<=2*SlotPadding) || ManuscriptCentreX<=ManuscriptRegion.Left || ManuscriptCentreX>=ManuscriptRegion.Right || ManuscriptBaseline>ManuscriptRegion.Baseline || ManuscriptBaseline<=ManuscriptRegion.Top)
            throw new ArgumentException("Library padding or manuscript anchor leaves no usable area.");
    }
    public LibraryPlacement Book(int slot, double width, double height)
    {
        Validate(); if(slot<0 || slot>=Capacity) throw new ArgumentOutOfRangeException(nameof(slot));
        var shelf=PublishedShelves[slot/BooksPerShelf];
        // Use the same limits on every shelf, even when shelf heights differ.
        double maxWidth=Math.Min(MaximumBookWidth,PublishedShelves.Min(s=>s.Width/BooksPerShelf-2*SlotPadding));
        double maxHeight=Math.Min(MaximumBookHeight,PublishedShelves.Min(s=>s.Height));
        return Fit(width,height,maxWidth,maxHeight,shelf.Left+(slot%BooksPerShelf+.5)*shelf.Width/BooksPerShelf,shelf.Baseline);
    }
    public LibraryPlacement Manuscript(double width,double height)
    {
        Validate();
        double maxWidth=Math.Min(MaximumManuscriptWidth,2*Math.Min(ManuscriptCentreX-ManuscriptRegion.Left,ManuscriptRegion.Right-ManuscriptCentreX));
        return Fit(width,height,maxWidth,Math.Min(MaximumManuscriptHeight,ManuscriptBaseline-ManuscriptRegion.Top),ManuscriptCentreX,ManuscriptBaseline);
    }
    private static LibraryPlacement Fit(double width,double height,double maxWidth,double maxHeight,double centre,double baseline)
    {
        if(!double.IsFinite(width+height) || width<=0 || height<=0) throw new ArgumentException("Invalid asset size.");
        double scale=Math.Min(maxWidth/width,maxHeight/height);
        return new(centre-width*scale/2,baseline-height*scale,width*scale,height*scale);
    }
}

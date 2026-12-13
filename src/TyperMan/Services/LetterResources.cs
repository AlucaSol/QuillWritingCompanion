using System.IO;
using System.Collections;
using System.Resources;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Core;
namespace TyperMan.Services;
public static class LetterResources
{
    private static readonly Dictionary<bool,ImageSource> Cache=[];
    public static LetterContentService Content()
    {
        using var stream=typeof(LetterResources).Assembly.GetManifestResourceStream("TyperMan.g.resources");
        if(stream is null)return new();
        using var resources=new ResourceReader(stream);
        var entries=resources.GetEnumerator();
        while(entries.MoveNext())
            if((string)entries.Key=="assets/generated/letters/catalogue.json" && entries.Value is Stream json)
                return new(System.Text.Json.JsonSerializer.Deserialize<LetterCatalogue>(json)!);
        return new();
    }
    public static ImageSource Mailbox(bool unread)
    {
        if(Cache.TryGetValue(unread,out var cached))return cached;
        var uri=new Uri($"pack://application:,,,/TyperMan;component/Assets/Generated/Letters/Mailbox_{(unread?"Mail":"Empty")}.png");
        try
        {
            using var stream=Application.GetResourceStream(uri)!.Stream;var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();image.Freeze();return Cache[unread]=image;
        }
        catch(IOException) { }
        var drawing=new DrawingGroup();using(var d=drawing.Open())
        {
            d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,160,180));
            d.DrawRectangle(Brushes.SaddleBrown,null,new Rect(72,100,14,75));
            d.DrawRoundedRectangle(Brushes.DarkSeaGreen,new Pen(Brushes.SaddleBrown,3),new Rect(18,40,120,70),24,24);
            d.DrawRoundedRectangle(unread?Brushes.DarkSlateGray:Brushes.OliveDrab,new Pen(Brushes.SaddleBrown,3),new Rect(20,43,45,64),20,20);
            if(unread){d.DrawRectangle(Brushes.Bisque,new Pen(Brushes.SaddleBrown,1),new Rect(27,72,30,24));d.DrawRectangle(Brushes.OliveDrab,null,new Rect(1,106,65,8));}
            d.DrawLine(new Pen(Brushes.Firebrick,5),new Point(100,73),unread?new Point(100,14):new Point(127,73));
            d.DrawRectangle(Brushes.Firebrick,null,unread?new Rect(100,14,23,16):new Rect(120,73,16,23));
        }
        drawing.Freeze();var fallback=new DrawingImage(drawing);fallback.Freeze();return Cache[unread]=fallback;
    }
}

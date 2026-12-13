using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TyperMan.Animation;
namespace TyperMan.ArtworkImporter;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            string root=Argument(args,"--root")??FindRoot();
            if(args.Contains("--preview")) { Preview(root,Argument(args,"--animation")); return 0; }
            var report=new ImportRunner().Run(root,args.Contains("--rebuild"),args.Contains("--validate"));
            foreach(var animation in report.Animations)
            {
                Console.WriteLine($"{animation.Animation}: {animation.Status} ({animation.Frames} playback frames)");
                foreach(string warning in animation.Warnings) Console.WriteLine("  WARNING: "+warning);
            }
            foreach(string error in report.Errors) Console.Error.WriteLine("ERROR: "+error);
            Console.WriteLine(report.Success ? "Artwork operation succeeded." : "Artwork operation failed; working generated assets were preserved.");
            return report.Success?0:1;
        }
        catch(Exception ex) { Console.Error.WriteLine("Artwork tool: "+ex.Message); return 1; }
    }
    private static string? Argument(string[] args,string name)
    {
        int index=Array.IndexOf(args,name);
        if(index<0) return null;
        if(index+1>=args.Length) throw new ArgumentException("Missing value for "+name);
        return args[index+1];
    }
    private static string FindRoot()
    {
        for(var directory=new DirectoryInfo(Environment.CurrentDirectory);directory is not null;directory=directory.Parent)
            if(File.Exists(Path.Combine(directory.FullName,"src","TyperMan","TyperMan.csproj"))) return directory.FullName;
        throw new DirectoryNotFoundException("Run from the repository or provide --root.");
    }
    private static void Preview(string root,string? state)
    {
        string generated=Path.Combine(root,"src","TyperMan","Assets","Generated");
        var manifest=JsonSerializer.Deserialize<AnimationManifest>(File.ReadAllText(Path.Combine(generated,"animations.json")),AnimationManifest.Json)!;
        manifest.Validate();
        if(manifest.Animations.Count==0) throw new InvalidDataException("No imported animations to preview. Add source PNGs and run Import Artwork first.");
        var app=new Application();
        using var player=new SpritePlayer();
        var image=new Image { Width=320,Height=320,Stretch=Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        var selector=new ComboBox { ItemsSource=manifest.Animations.Keys,Margin=new Thickness(10) };
        var panel=new DockPanel(); DockPanel.SetDock(selector,Dock.Top);panel.Children.Add(selector);
        var tiles=new DrawingGroup();
        using(var dc=tiles.Open()) { dc.DrawRectangle(Brushes.White,null,new Rect(0,0,20,20));dc.DrawRectangle(Brushes.LightGray,null,new Rect(0,0,10,10));dc.DrawRectangle(Brushes.LightGray,null,new Rect(10,10,10,10)); }
        var background=new DrawingBrush(tiles) { TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,20,20) };
        var surface=new Border { Background=background,Child=image,Margin=new Thickness(10) };panel.Children.Add(surface);
        player.FrameChanged+=()=>image.Source=player.CurrentFrame;
        var decoded=new Dictionary<string,ImageSource>();
        selector.SelectionChanged+=(_,_) =>
        {
            var clip=manifest.Animations[(string)selector.SelectedItem];
            var frames=clip.Frames.Select(frame=>
            {
                if(!decoded.TryGetValue(frame.Resource,out var bitmap)) decoded[frame.Resource]=bitmap=FrameProcessor.LoadPng(Path.Combine(generated,frame.Resource));
                return bitmap;
            }).ToArray();
            player.Play(clip,frames);
        };
        selector.SelectedItem=state is not null && manifest.Animations.ContainsKey(state)?state:manifest.Animations.Keys.First();
        var window=new Window { Title="TyperMan artwork preview — processed assets",Width=380,Height=440,Content=panel };
        window.Closed+=(_,_)=>player.Stop();
        app.Run(window);
    }
}

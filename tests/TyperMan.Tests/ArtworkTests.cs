using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Animation;
using TyperMan.ArtworkImporter;
using TyperMan.Core;
namespace TyperMan.Tests;
internal static partial class Program
{
    private static void ArtworkTests()
    {
        Test("character output size is shared and cannot vary by animation", () =>
        {
            var config=Config(2); config.OutputFrameSize=384; Throws(config.Validate);
            config.OutputFrameSize=ArtworkStates.DefaultFrameSize; config.Validate();
        });
        Test("two by two slicing uses actual resolution and deterministic odd boundaries", () =>
        {
            foreach(int size in new[]{1024,1536,1025})
            {
                var cells=FrameProcessor.Cells(Config(2),size,size);
                Equal(4,cells.Length); Equal(new Int32Rect(0,0,cells[0].Width,cells[0].Height),cells[0]);
                Equal(cells[0].Width,cells[1].X); Equal(cells[0].Height,cells[2].Y);
                Equal(size,cells[3].X+cells[3].Width); Equal(size,cells[3].Y+cells[3].Height);
                Check(Math.Abs(cells[0].Width-cells[3].Width)<=1);
                if(size%2==0) Check(cells.All(r=>r.Width==size/2 && r.Height==size/2));
            }
        });
        WithTemp(directory=>Test("full canvas preserves padding placement and scale regardless of silhouette or source DPI",()=>
        {
            byte[]? reference=null;
            foreach(int dpi in new[]{72,96,300})
            {
                const int size=512; var pixels=new byte[size*size*4];
                for(int cell=0;cell<4;cell++)
                    for(int y=180;y<200;y++) for(int x=40;x<80+cell*20;x++)
                    { int p=(((cell/2)*256+y)*size+(cell%2)*256+x)*4;pixels[p+2]=255;pixels[p+3]=255; }
                string sheet=Path.Combine(directory,$"dpi{dpi}.png");
                FrameProcessor.SavePng(BitmapSource.Create(size,size,dpi,dpi,PixelFormats.Bgra32,null,pixels,size*4),sheet);
                var config=Config(2);config.FrameOrder=[1,2];
                string output=Path.Combine(directory,$"out{dpi}"),diagnostic=Path.Combine(directory,$"diag{dpi}");
                FrameProcessor.Process(config,sheet,output,Path.Combine(directory,$"preview{dpi}.png"),[],diagnostic);
                Equal(2,Directory.GetFiles(output,"*.png").Length);Equal(4,Directory.GetFiles(diagnostic,"*.png").Length);
                for(int cell=1;cell<=4;cell++)
                {
                    var frame=FrameProcessor.LoadPng(Path.Combine(diagnostic,$"frame_{cell:000}.png"));
                    Equal(256,frame.PixelWidth);Equal(256,frame.PixelHeight);
                    Check(Math.Abs(frame.DpiX-96)<.02 && Math.Abs(frame.DpiY-96)<.02);
                    var result=FrameProcessor.Pixels(frame);
                    Equal((byte)0,result[(179*256+50)*4+3]);Equal((byte)255,result[(180*256+40)*4+3]);
                    Equal((byte)0,result[(200*256+50)*4+3]);Equal((byte)0,result[3]);
                    if(cell==1) { if(reference is not null) Check(reference.SequenceEqual(result)); else reference=result; }
                }
            }
        }));
        Test("input-driven sprite alternates once per pulse without a timer and resets on state changes", () =>
        {
            using var player=new SpritePlayer();
            var a=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[]{0,0,0,0},4);
            var b=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[]{0,0,255,255},4);
            a.Freeze();b.Freeze();var clip=Clip(AnimationLoopMode.Loop,2);
            player.Play(clip,[a,b],inputDriven:true);Check(!player.IsRunning);Check(ReferenceEquals(a,player.CurrentFrame));
            player.AdvanceOnInput();Check(ReferenceEquals(b,player.CurrentFrame));Check(!player.IsRunning);
            player.Stop();player.Play(clip,[a,b],inputDriven:true);Check(ReferenceEquals(a,player.CurrentFrame));
            player.AdvanceOnInput();Check(ReferenceEquals(b,player.CurrentFrame));Check(!player.IsRunning);
        });
        Test("artwork proportional boundaries cover 1024 square without gaps", () =>
        {
            var c=Config(3); var cells=FrameProcessor.Cells(c,1024,1024);
            Equal(9,cells.Length); Equal(0,cells[0].X); Equal(1024,cells[2].X+cells[2].Width);
            Equal(cells[0].X+cells[0].Width,cells[1].X);Equal(cells[1].X+cells[1].Width,cells[2].X);
            Equal(1024,cells[8].Y+cells[8].Height); Equal(341,cells[3].Y);
        });
        Test("artwork margins spacing grid offsets and source crop", () =>
        {
            var c=Config(2);c.SourceCrop=new(){X=4,Y=4,Width=90,Height=90};
            c.Grid.MarginLeft=2;c.Grid.MarginRight=2;c.Grid.MarginTop=2;c.Grid.MarginBottom=2;c.Grid.SpacingX=2;c.Grid.SpacingY=2;c.Grid.OffsetX=1;
            var cells=FrameProcessor.Cells(c,100,100);Equal(7,cells[0].X);Equal(6,cells[0].Y);Equal(42,cells[0].Width);Equal(51,cells[1].X);
        });
        Test("artwork invalid grid frame indices and crop rejected", () =>
        {
            var c=Config(2);c.FrameOrder=[0];Throws(()=>c.Validate());c.FrameOrder=[5];Throws(()=>c.Validate());
            c=Config(2);c.Grid.Rows=3;Throws(()=>c.Validate());
            c=Config(1);c.SourceCrop=new(){X=80,Y=0,Width=40,Height=100};Throws(()=>FrameProcessor.Cells(c,100,100));
            c=Config(1);c.SourceFile="../sheet.png";Throws(()=>c.Validate());
        });
        WithTemp(directory=>
        {
            foreach(int grid in new[]{1,2,3,4})
            Test($"artwork {grid}x{grid} slices and preserves dimensions and alpha", () =>
            {
                string source=Path.Combine(directory,$"sheet{grid}.png");Synthetic(source,grid==3?1024:128*grid,grid);
                var c=Config(grid); var warnings=new List<string>();
                var clip=FrameProcessor.Process(c,source,Path.Combine(directory,"frames"+grid),Path.Combine(directory,"preview"+grid+".png"),warnings);
                Equal(grid*grid,clip.Frames.Count);clip.Validate();
                for(int i=0;i<clip.Frames.Count;i++)
                {
                    var bitmap=FrameProcessor.LoadPng(Path.Combine(directory,"frames"+grid,$"frame_{i+1:000}.png"));
                    Equal(256,bitmap.PixelWidth);Equal(256,bitmap.PixelHeight);
                    var pixels=FrameProcessor.Pixels(bitmap);Equal((byte)0,pixels[3]); Check(pixels[(128*256+128)*4+3]>240);
                    Equal($"Character/Typing/frame_{i+1:000}.png",clip.Frames[i].Resource);
                    // Each synthetic cell has a different red value: verifies row-major identity.
                    Check(Math.Abs(pixels[(128*256+128)*4+2]-(30+i*12))<=2);
                }
            });
            Test("artwork explicit order repeats omissions and timing overrides", () =>
            {
                var c=Config(2);c.FrameOrder=[3,1,3];c.FrameOverrides=[new(){Frame=3,DurationMs=250}];
                var clip=FrameProcessor.Process(c,Path.Combine(directory,"sheet2.png"),Path.Combine(directory,"order"),Path.Combine(directory,"order.png"),[]);
                Equal(3,clip.Frames.Count);Equal("Character/Typing/frame_003.png",clip.Frames[0].Resource);
                Equal(clip.Frames[0].Resource,clip.Frames[2].Resource);Equal(250,clip.Frames[0].DurationMs);
                Check(!File.Exists(Path.Combine(directory,"order","frame_002.png")));
            });
            Test("artwork alignment and per-frame crop preserve shared scale", () =>
            {
                var c=Config(2);c.FrameOrder=[1,2];c.Alignment.OffsetX=4;c.FrameOverrides=[new(){Frame=1,OffsetX=8,OffsetY=6},new(){Frame=2,Crop=new(){X=144,Y=16,Width=96,Height=96}}];
                FrameProcessor.Process(c,Path.Combine(directory,"sheet2.png"),Path.Combine(directory,"aligned"),Path.Combine(directory,"aligned.png"),[]);
                var bitmap=FrameProcessor.LoadPng(Path.Combine(directory,"aligned","frame_001.png"));var pixels=FrameProcessor.Pixels(bitmap);
                // Original visible region begins at 32 output px; +12 moves it right to 44.
                Equal((byte)0,pixels[(80*256+38)*4+3]); Check(pixels[(80*256+50)*4+3]>200);
                c.FrameOverrides=[new(){Frame=1,Crop=new(){X=-1,Y=0,Width=100,Height=100}}];
                Throws(()=>FrameProcessor.Process(c,Path.Combine(directory,"sheet2.png"),Path.Combine(directory,"bad"),Path.Combine(directory,"bad.png"),[]));
            });
            Test("artwork opaque background and empty selected frame fail", () =>
            {
                string opaque=Path.Combine(directory,"opaque.png");Synthetic(opaque,128,1,opaque:true);
                Throws(()=>FrameProcessor.Process(Config(1),opaque,Path.Combine(directory,"opaque"),Path.Combine(directory,"o.png"),[]));
                string blank=Path.Combine(directory,"blank.png");Synthetic(blank,128,1,blank:true);
                Throws(()=>FrameProcessor.Process(Config(1),blank,Path.Combine(directory,"blank"),Path.Combine(directory,"b.png"),[]));
            });
            Test("artwork import cache transaction validation and stale-frame removal", () =>
            {
                string root=Path.Combine(directory,"repo");PrepareRepo(root);
                var c=Config(2);string config=Path.Combine(root,"Artwork","Character","Typing","import.json");
                WriteConfig(config,c);Synthetic(Path.Combine(Path.GetDirectoryName(config)!,"sheet.png"),256,2);
                var runner=new ImportRunner();var first=runner.Run(root);Check(first.Success);
                string generated=Path.Combine(root,"src","TyperMan","Assets","Generated");
                string manifest=Path.Combine(generated,"animations.json");string snapshot=File.ReadAllText(manifest);
                var second=runner.Run(root);Check(second.Success);Equal("Unchanged",second.Animations.First(a=>a.Animation=="Typing").Status);
                c.FrameOrder=[3,1,3];c.FrameDurationMs=300;WriteConfig(config,c);
                var validation=runner.Run(root,validate:true);Check(validation.Success);Equal(snapshot,File.ReadAllText(manifest));
                var changed=runner.Run(root);Check(changed.Success);Equal("Processed",changed.Animations.First(a=>a.Animation=="Typing").Status);
                Check(!File.Exists(Path.Combine(generated,"Character","Typing","frame_004.png")));
                var parsed=JsonSerializer.Deserialize<AnimationManifest>(File.ReadAllText(manifest),AnimationManifest.Json)!;parsed.Validate();
                Equal(300,parsed.Animations["Typing"].Frames[0].DurationMs);
                var assetsBefore=Directory.GetFiles(generated,"*",SearchOption.AllDirectories).ToDictionary(p=>p,p=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p))));
                c.FrameOrder=[99];WriteConfig(config,c);Check(!runner.Run(root).Success);
                foreach(var (file,hash) in assetsBefore)Equal(hash,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file))));
                c.FrameOrder=[1];WriteConfig(config,c);Check(runner.Run(root,rebuild:true).Success);
                // Required missing file is an error; optional absence retains the working animation.
                c.SourceFile="missing.png";WriteConfig(config,c);Check(!runner.Run(root).Success);
                c.Required=false;WriteConfig(config,c);Check(runner.Run(root).Success);
                Check(File.Exists(Path.Combine(generated,"Character","Typing","frame_001.png")));
                // Player reset is confined to its own directory and cannot touch repository artwork.
                string save=Path.Combine(directory,"player","TyperMan");var store=new PersistenceService(save);
                store.Save("settings.json",new AppSettings());store.DisableSaving();store.DeleteApplicationData();
                Check(File.Exists(config)&&File.Exists(manifest)&&File.Exists(Path.Combine(generated,"Character","Typing","frame_001.png")));
            });
        });
        Test("sprite loop modes respect explicit sequence and endpoints", () =>
        {
            var loop=Clip(AnimationLoopMode.Loop,3);var cursor=new PlaybackCursor(loop);
            Equal(0,cursor.FrameIndex);cursor.Advance();Equal(1,cursor.FrameIndex);Equal(101,cursor.DurationMs);cursor.Advance();cursor.Advance();Equal(0,cursor.FrameIndex);
            cursor=new PlaybackCursor(Clip(AnimationLoopMode.PingPong,3));var indices=new List<int>{cursor.FrameIndex};
            for(int i=0;i<4;i++){cursor.Advance();indices.Add(cursor.FrameIndex);}Check(indices.SequenceEqual(new[]{0,1,2,1,0}));
            cursor=new PlaybackCursor(Clip(AnimationLoopMode.Once,3));for(int i=0;i<3;i++)cursor.Advance();Check(!cursor.IsRunning);Equal(0,cursor.FrameIndex);
            cursor=new PlaybackCursor(Clip(AnimationLoopMode.HoldLastFrame,3));for(int i=0;i<3;i++)cursor.Advance();Check(!cursor.IsRunning);Equal(2,cursor.FrameIndex);
        });
        Test("sprite static image never starts a timer and state replacement stops old playback", () =>
        {
            using var player=new SpritePlayer();
            var image=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[]{0,0,0,0},4);image.Freeze();
            player.Play(Clip(AnimationLoopMode.Loop,1),[image]);Check(!player.IsRunning);
            player.Play(Clip(AnimationLoopMode.Loop,2),[image,image]);Check(player.IsRunning);
            player.Play(Clip(AnimationLoopMode.Once,1),[image]);Check(!player.IsRunning);
            player.Stop();Check(!player.IsRunning);
        });
    }
    private static ImportConfig Config(int grid)=>new(){Animation="Typing",Grid=new(){Columns=grid,Rows=grid},FrameOrder=Enumerable.Range(1,grid*grid).ToArray()};
    private static AnimationClip Clip(AnimationLoopMode mode,int count)=>new(){LoopMode=mode,Frames=Enumerable.Range(0,count).Select(i=>new AnimationFrame{Resource=$"Character/Typing/frame_{i:000}.png",DurationMs=100+i}).ToList()};
    private static void Throws(Action action){bool thrown=false;try{action();}catch(Exception ex)when(ex is InvalidDataException or IOException or ArgumentException){thrown=true;}Check(thrown);}
    private static void PrepareRepo(string root){Directory.CreateDirectory(Path.Combine(root,"src","TyperMan"));File.WriteAllText(Path.Combine(root,"src","TyperMan","TyperMan.csproj"),"<Project/>");}
    private static void WriteConfig(string path,ImportConfig config){Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,JsonSerializer.Serialize(config,AnimationManifest.Json));}
    private static void Synthetic(string path,int size,int grid,bool opaque=false,bool blank=false)
    {
        var pixels=new byte[size*size*4];
        var cells=FrameProcessor.Cells(Config(grid),size,size);
        if(opaque)for(int i=3;i<pixels.Length;i+=4)pixels[i]=255;
        if(!blank)for(int index=0;index<cells.Length;index++)
        {
            var cell=cells[index];int pad=cell.Width/8;
            for(int y=cell.Y+pad;y<cell.Y+cell.Height-pad;y++)for(int x=cell.X+pad;x<cell.X+cell.Width-pad;x++)
            {int p=(y*size+x)*4;pixels[p]=80;pixels[p+1]=100;pixels[p+2]=(byte)(30+index*12);pixels[p+3]=255;}
        }
        FrameProcessor.SavePng(BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4),path);
    }
}


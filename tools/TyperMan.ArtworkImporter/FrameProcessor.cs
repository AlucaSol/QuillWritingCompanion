using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Animation;
namespace TyperMan.ArtworkImporter;

public static class FrameProcessor
{
    public static BitmapSource LoadPng(string path)
    {
        using var stream = File.OpenRead(path);
        var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var image = decoder.Frames[0];
        if (image.PixelWidth > 8192 || image.PixelHeight > 8192) throw new InvalidDataException("Source exceeds the 8192 pixel safety limit.");
        var result = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0); result.Freeze(); return result;
    }
    public static Int32Rect[] Cells(ImportConfig config, int width, int height)
    {
        config.Validate();
        var crop = config.SourceCrop ?? new CropRect { Width = width, Height = height };
        CheckCrop(crop, width, height);
        var g = config.Grid;
        long usableW = (long)crop.Width - g.MarginLeft - g.MarginRight - (long)(g.Columns - 1) * g.SpacingX;
        long usableH = (long)crop.Height - g.MarginTop - g.MarginBottom - (long)(g.Rows - 1) * g.SpacingY;
        if (usableW < g.Columns || usableH < g.Rows) throw new InvalidDataException("Margins/spacing leave no usable cells.");
        int Boundary(long size, int index, int count) => checked((int)Math.Round(size * (double)index / count, MidpointRounding.AwayFromZero));
        var cells = new List<Int32Rect>();
        for (int row = 0; row < g.Rows; row++)
        for (int col = 0; col < g.Columns; col++)
        {
            int left = Boundary(usableW,col,g.Columns), right = Boundary(usableW,col+1,g.Columns);
            int top = Boundary(usableH,row,g.Rows), bottom = Boundary(usableH,row+1,g.Rows);
            var rect = new CropRect { X = checked(crop.X+g.MarginLeft+g.OffsetX+left+col*g.SpacingX),
                Y = checked(crop.Y+g.MarginTop+g.OffsetY+top+row*g.SpacingY), Width=right-left, Height=bottom-top };
            CheckCrop(rect,width,height); cells.Add(new Int32Rect(rect.X,rect.Y,rect.Width,rect.Height));
        }
        return cells.ToArray();
    }
    public static void CheckCrop(CropRect crop, int width, int height)
    {
        if (crop.Width < 1 || crop.Height < 1 || crop.X < 0 || crop.Y < 0 || (long)crop.X+crop.Width > width || (long)crop.Y+crop.Height > height)
            throw new InvalidDataException("Crop rectangle is outside the source image.");
    }
    public static byte[] Pixels(BitmapSource bitmap)
    {
        var bgra = bitmap.Format == PixelFormats.Bgra32 ? bitmap : new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[checked(bgra.PixelWidth*bgra.PixelHeight*4)];
        bgra.CopyPixels(pixels,bgra.PixelWidth*4,0); return pixels;
    }
    private static (Int32Rect Bounds, int Transparent) Inspect(BitmapSource image)
    {
        var pixels = Pixels(image);
        int minX=image.PixelWidth,minY=image.PixelHeight,maxX=-1,maxY=-1,transparent=0;
        for(int y=0;y<image.PixelHeight;y++)
        for(int x=0;x<image.PixelWidth;x++)
        {
            byte alpha=pixels[(y*image.PixelWidth+x)*4+3];
            if(alpha<255) transparent++;
            if(alpha>8) { minX=Math.Min(minX,x);minY=Math.Min(minY,y);maxX=Math.Max(maxX,x);maxY=Math.Max(maxY,y); }
        }
        return (maxX<0 ? Int32Rect.Empty : new Int32Rect(minX,minY,maxX-minX+1,maxY-minY+1),transparent);
    }
    public static AnimationClip Process(ImportConfig config, string source, string output, string preview, List<string> warnings, string? alignmentOutput = null)
    {
        var sheet=LoadPng(source);
        if(sheet.PixelWidth!=sheet.PixelHeight) throw new InvalidDataException("Character source canvas must be square; no automatic aspect correction is applied.");
        var sourceStats=Inspect(sheet);
        if(sourceStats.Transparent==0) throw new InvalidDataException(source + ": no genuine alpha transparency. Supply a transparent PNG; drawn white/black/checkerboard backgrounds are not removed.");
        if(sourceStats.Transparent < sheet.PixelWidth*(long)sheet.PixelHeight/1000) warnings.Add("Less than 0.1% of the source has transparency; inspect its background.");
        var cells=Cells(config,sheet.PixelWidth,sheet.PixelHeight);
        foreach(var correction in config.FrameOverrides)
            if(correction.Crop is not null) CheckCrop(correction.Crop,sheet.PixelWidth,sheet.PixelHeight);
        var rects = new Dictionary<int,Int32Rect>();
        foreach(var index in alignmentOutput is null ? config.FrameOrder.Distinct() : Enumerable.Range(1, cells.Length))
        {
            var custom=config.FrameOverrides.FirstOrDefault(f=>f.Frame==index)?.Crop;
            if(custom is not null) { CheckCrop(custom,sheet.PixelWidth,sheet.PixelHeight); rects[index]=new(custom.X,custom.Y,custom.Width,custom.Height); }
            else rects[index]=cells[index-1];
        }
        // One common scale, computed from cell/crop CANVASES, never individual visible bounds.
        double extent=Math.Max(cells.Max(r=>Math.Max(r.Width,r.Height)),config.FrameOrder.Select(i=>rects[i]).Max(r=>Math.Max(r.Width,r.Height)));
        double scale=config.OutputFrameSize/extent;
        var clip=new AnimationClip { FrameSize=config.OutputFrameSize,LoopMode=config.LoopMode };
        var images=new Dictionary<int,BitmapSource>();
        var hashes=new Dictionary<string,int>();
        Rect? baseline=null;
        Directory.CreateDirectory(output);
        foreach(var (index,rect) in rects.OrderBy(p=>p.Key))
        {
            var crop=new CroppedBitmap(sheet,rect); crop.Freeze();
            var stats=Inspect(crop);
            if(stats.Bounds.IsEmpty && config.FrameOrder.Contains(index)) throw new InvalidDataException($"Frame {index} is fully transparent.");
            if(stats.Bounds.IsEmpty) warnings.Add($"Unselected frame {index} is fully transparent; shown as empty in the alignment preview.");
            if(stats.Bounds.X==0 || stats.Bounds.Y==0 || stats.Bounds.X+stats.Bounds.Width==rect.Width || stats.Bounds.Y+stats.Bounds.Height==rect.Height)
                warnings.Add($"Frame {index}: visible artwork touches a cell boundary; check clipping and safety padding.");
            var bounds=new Rect(stats.Bounds.X/extent,stats.Bounds.Y/extent,stats.Bounds.Width/extent,stats.Bounds.Height/extent);
            if(baseline is { } b && (Math.Abs(bounds.Width-b.Width)>.15 || Math.Abs(bounds.Height-b.Height)>.15 ||
                Math.Abs(bounds.X+bounds.Width/2-b.X-b.Width/2)>.10 || Math.Abs(bounds.Y+bounds.Height/2-b.Y-b.Height/2)>.10))
                warnings.Add($"Frame {index}: visible size/position differs substantially from the first selected cell. Review alignment manually.");
            baseline ??= bounds;
            var correction=config.FrameOverrides.FirstOrDefault(f=>f.Frame==index);
            double x=(config.OutputFrameSize-rect.Width*scale)/2+config.Alignment.OffsetX+(correction?.OffsetX??0);
            double y=(config.OutputFrameSize-rect.Height*scale)/2+config.Alignment.OffsetY+(correction?.OffsetY??0);
            if(x+stats.Bounds.X*scale<0 || y+stats.Bounds.Y*scale<0 || x+(stats.Bounds.X+stats.Bounds.Width)*scale>config.OutputFrameSize || y+(stats.Bounds.Y+stats.Bounds.Height)*scale>config.OutputFrameSize)
                warnings.Add($"Frame {index}: configured offset clips visible content on the output canvas.");
            var visual=new DrawingVisual(); RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            using(var drawing=visual.RenderOpen()) drawing.DrawImage(crop,new Rect(x,y,rect.Width*scale,rect.Height*scale));
            var target=new RenderTargetBitmap(config.OutputFrameSize,config.OutputFrameSize,96,96,PixelFormats.Pbgra32);
            target.Render(visual); target.Freeze();
            if(Inspect(target).Bounds.IsEmpty && config.FrameOrder.Contains(index)) throw new InvalidDataException($"Frame {index} becomes fully transparent after alignment.");
            var hash=Convert.ToHexString(SHA256.HashData(Pixels(target)));
            if(hashes.TryGetValue(hash,out int duplicate)) warnings.Add($"Frames {duplicate} and {index} are identical after processing.");
            else hashes[hash]=index;
            images[index]=target;
            if(config.FrameOrder.Contains(index)) SavePng(target,Path.Combine(output,$"frame_{index:000}.png"));
            if(alignmentOutput is not null) SavePng(target,Path.Combine(alignmentOutput,$"frame_{index:000}.png"));
        }
        foreach(int index in config.FrameOrder)
            clip.Frames.Add(new AnimationFrame { Resource=$"Character/{config.Animation}/frame_{index:000}.png",DurationMs=config.FrameOverrides.FirstOrDefault(f=>f.Frame==index)?.DurationMs??config.FrameDurationMs });
        clip.Validate(); ContactSheet(config,images,preview); return clip;
    }
    public static void SavePng(BitmapSource source,string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(source));
        using var stream=File.Create(path); encoder.Save(stream);
    }
    private static void ContactSheet(ImportConfig config,Dictionary<int,BitmapSource> images,string path)
    {
        const int tile=160, label=24;
        int columns=Math.Min(6,config.FrameOrder.Length), rows=(config.FrameOrder.Length+columns-1)/columns;
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            for(int i=0;i<config.FrameOrder.Length;i++)
            {
                int x=i%columns*tile,y=i/columns*(tile+label);
                for(int cy=0;cy<tile;cy+=16) for(int cx=0;cx<tile;cx+=16)
                    drawing.DrawRectangle((cx/16+cy/16)%2==0?Brushes.LightGray:Brushes.White,null,new Rect(x+cx,y+cy,16,16));
                drawing.DrawImage(images[config.FrameOrder[i]],new Rect(x,y,tile,tile));
                drawing.DrawRectangle(Brushes.White,null,new Rect(x,y+tile,tile,label));
                var text=new FormattedText($"{i+1}: cell {config.FrameOrder[i]}",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,Brushes.Black,1);
                drawing.DrawText(text,new Point(x+4,y+tile+3));
            }
        }
        var bitmap=new RenderTargetBitmap(columns*tile,rows*(tile+label),96,96,PixelFormats.Pbgra32);bitmap.Render(visual);SavePng(bitmap,path);
    }
}

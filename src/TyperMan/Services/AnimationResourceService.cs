using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Animation;
using TyperMan.Core;
namespace TyperMan.Services;

public sealed record ResolvedAnimation(AnimationClip Clip, IReadOnlyList<ImageSource> Frames, string SourceState);
public sealed class AnimationResourceService
{
    public static AnimationResourceService Shared { get; } = new();
    private readonly AnimationManifest _manifest;
    private readonly Dictionary<string,ImageSource> _images = [];
    private readonly Dictionary<CharacterState,ResolvedAnimation> _resolved = [];
    private readonly CharacterAssetService _fallback = new();
    public string? Warning { get; private set; }
    public int DecodedFrameCount => _images.Count;
    private AnimationResourceService()
    {
        try
        {
            using var stream=Application.GetResourceStream(ResourceUri("animations.json"))?.Stream ?? throw new IOException("Animation manifest is missing.");
            _manifest=JsonSerializer.Deserialize<AnimationManifest>(stream,AnimationManifest.Json) ?? throw new InvalidDataException("Empty manifest.");
            _manifest.Validate();
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or ArgumentException)
        {
            _manifest=new(); Warning=ex.Message;
        }
    }
    public static Uri ResourceUri(string relative) => new($"pack://application:,,,/TyperMan;component/Assets/Generated/{relative}");
    public ResolvedAnimation Resolve(CharacterState state)
    {
        if(_resolved.TryGetValue(state,out var cached)) return cached;
        if(_manifest.Animations.TryGetValue(state.ToString(),out var clip))
        {
            try
            {
                var images=clip.Frames.Select(frame=>Load(frame.Resource,clip.FrameSize)).ToArray();
                return _resolved[state]=new(clip,images,state.ToString());
            }
            catch(Exception ex) when(ex is IOException or InvalidDataException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException)
            {
                Warning=$"{state}: {ex.Message}";
            }
        }
        CharacterState? parent=state switch
        {
            CharacterState.Typing=>CharacterState.Idle, CharacterState.SpeedTyping=>CharacterState.Typing,
            CharacterState.SleepingTyping=>CharacterState.Sleeping, CharacterState.Resting or CharacterState.Celebration=>CharacterState.Idle,
            _=>null
        };
        if(parent.HasValue) return _resolved[state]=Resolve(parent.Value);
        var fallbackClip=new AnimationClip { Frames=[new AnimationFrame { Resource="Character/Fallback/frame.png",DurationMs=1000 }] };
        return _resolved[state]=new(fallbackClip,[NormalizeFallback(_fallback.Get(state))],"Existing "+state);
    }
    private static BitmapSource NormalizeFallback(ImageSource source)
    {
        const int size = ArtworkStates.DefaultFrameSize;
        double width = source is BitmapSource bitmap ? bitmap.PixelWidth : source.Width;
        double height = source is BitmapSource pixels ? pixels.PixelHeight : source.Height;
        double scale = size / Math.Max(width, height);
        var visual = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var draw = visual.RenderOpen())
            draw.DrawImage(source, new Rect((size - width * scale) / 2, (size - height * scale) / 2, width * scale, height * scale));
        var result = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual); result.Freeze(); return result;
    }
    private ImageSource Load(string resource,int frameSize)
    {
        if(_images.TryGetValue(resource,out var image)) return image;
        using var stream=Application.GetResourceStream(ResourceUri(resource))?.Stream ?? throw new IOException("Missing processed PNG: "+resource);
        var bitmap=new BitmapImage();
        bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();
        if(frameSize != ArtworkStates.DefaultFrameSize || bitmap.PixelWidth!=frameSize || bitmap.PixelHeight!=frameSize
            || Math.Abs(bitmap.DpiX-96)>.02 || Math.Abs(bitmap.DpiY-96)>.02)
            throw new InvalidDataException("Processed frame must match the common square canvas at 96 DPI; rebuild artwork.");
        bitmap.Freeze(); return _images[resource]=bitmap;
    }
}

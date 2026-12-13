using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Core;

namespace TyperMan.Services;

public sealed class CharacterAssetService
{
    private readonly Dictionary<CharacterState, ImageSource> _cache = [];
    public ImageSource Get(CharacterState state)
    {
        if (_cache.TryGetValue(state, out var cached)) return cached;
        ImageSource source;
        try
        {
            var uri = new Uri($"pack://application:,,,/TyperMan;component/Assets/Character/{state}/0.png");
            using var stream = Application.GetResourceStream(uri)?.Stream;
            if (stream is null) throw new IOException();
            var bitmap = new BitmapImage();
            bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze();
            source = bitmap;
        }
        catch (IOException)
        {
            source = state == CharacterState.Idle ? (ImageSource)Application.Current.FindResource("MushroomPlaceholder") : Get(CharacterState.Idle);
            if (state is CharacterState.Sleeping or CharacterState.Typing && source is DrawingImage drawing)
            {
                var group = (DrawingGroup)drawing.Drawing.Clone();
                if (state == CharacterState.Sleeping)
                {
                    group.Children[6] = new GeometryDrawing(new SolidColorBrush(Color.FromRgb(68,60,55)), null,
                        Geometry.Parse("M 143,103 L 152,103 152,106 143,106 Z M 164,103 L 173,103 173,106 164,106 Z M 153,115 L 162,115 162,118 153,118 Z"));
                    group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(68,60,55)), null,
                        Geometry.Parse("M 216,40 L 229,40 229,43 220,51 229,51 229,54 216,54 216,51 225,43 216,43 Z")));
                }
                else group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(121,139,112)), null,
                    Geometry.Parse("M 105,101 L 109,99 115,109 111,111 Z M 108,116 L 118,116 118,119 108,119 Z")));
                source = new DrawingImage(group);
            }
        }
        if (source.CanFreeze) source.Freeze();
        return _cache[state] = source;
    }
}

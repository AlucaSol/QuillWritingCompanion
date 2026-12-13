using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TyperMan.Animation;

namespace TyperMan.ArtworkImporter;
public static class AlignmentPreview
{
    public static void Create(string stagedPreviews, string cachedPreviews)
    {
        const int tile = 160, label = 42, title = 130;
        var rows = ArtworkStates.All.Select(state =>
        {
            string staged = Path.Combine(stagedPreviews, "alignment", state);
            string folder = Directory.Exists(staged) ? staged : Path.Combine(cachedPreviews, "alignment", state);
            return (State: state, Files: Directory.Exists(folder) ? Directory.GetFiles(folder, "frame_*.png").Order().ToArray() : []);
        }).Where(row => row.Files.Length > 0).ToArray();
        if (rows.Length == 0) return;
        int columns = rows.Max(row => row.Files.Length);
        var visual = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var draw = visual.RenderOpen())
        {
            draw.DrawRectangle(Brushes.White, null, new Rect(0, 0, title + columns * tile, rows.Length * (tile + label)));
            void Text(string text, double x, double y) => draw.DrawText(new FormattedText(text, CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, Brushes.Black, 1), new Point(x, y));
            for (int row = 0; row < rows.Length; row++)
            {
                int y = row * (tile + label); Text(rows[row].State, 4, y + 8);
                for (int col = 0; col < rows[row].Files.Length; col++)
                {
                    int x = title + col * tile;
                    for (int cy = 0; cy < tile; cy += 16) for (int cx = 0; cx < tile; cx += 16)
                        draw.DrawRectangle((cx / 16 + cy / 16) % 2 == 0 ? Brushes.LightGray : Brushes.WhiteSmoke, null, new Rect(x + cx, y + cy, 16, 16));
                    var bitmap = FrameProcessor.LoadPng(rows[row].Files[col]);
                    draw.DrawImage(bitmap, new Rect(x, y, tile, tile));
                    draw.DrawRectangle(null, new Pen(Brushes.DimGray, 1), new Rect(x + .5, y + .5, tile - 1, tile - 1));
                    var guide = new Pen(Brushes.Teal, .7) { DashStyle = DashStyles.Dash };
                    draw.DrawLine(guide, new Point(x + tile / 2, y), new Point(x + tile / 2, y + tile));
                    draw.DrawLine(guide, new Point(x, y + tile / 2), new Point(x + tile, y + tile / 2));
                    draw.DrawLine(new Pen(Brushes.OrangeRed, .8), new Point(x, y + tile * .8), new Point(x + tile, y + tile * .8));
                    Text($"Cell {col + 1}: {bitmap.PixelWidth} x {bitmap.PixelHeight}\n96 DPI | baseline 80%", x + 4, y + tile + 3);
                }
            }
        }
        var result = new RenderTargetBitmap(title + columns * tile, rows.Length * (tile + label), 96, 96, PixelFormats.Pbgra32);
        result.Render(visual); FrameProcessor.SavePng(result, Path.Combine(stagedPreviews, "alignment.png"));
    }
}

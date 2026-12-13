using TyperMan.Animation;
namespace TyperMan.ArtworkImporter;

public sealed class ImportConfig
{
    public int SchemaVersion { get; set; } = 1;
    public string Animation { get; set; } = "";
    public string SourceFile { get; set; } = "sheet.png";
    public bool Required { get; set; } = true;
    public GridSpec Grid { get; set; } = new();
    public int OutputFrameSize { get; set; } = ArtworkStates.DefaultFrameSize;
    public int FrameDurationMs { get; set; } = 125;
    public AnimationLoopMode LoopMode { get; set; }
    public int[] FrameOrder { get; set; } = [1];
    public Offset Alignment { get; set; } = new();
    public CropRect? SourceCrop { get; set; }
    public FrameOverride[] FrameOverrides { get; set; } = [];
    public void Validate()
    {
        if (SchemaVersion != 1 || !ArtworkStates.All.Contains(Animation)) throw new InvalidDataException("Unknown schema or animation.");
        if (Grid is null || Grid.Columns != Grid.Rows || Grid.Rows is < 1 or > 4) throw new InvalidDataException("Grid must be 1x1, 2x2, 3x3 or 4x4.");
        if (Grid.MarginLeft < 0 || Grid.MarginTop < 0 || Grid.MarginRight < 0 || Grid.MarginBottom < 0 || Grid.SpacingX < 0 || Grid.SpacingY < 0) throw new InvalidDataException("Margins and spacing must be nonnegative.");
        if (OutputFrameSize != ArtworkStates.DefaultFrameSize) throw new InvalidDataException($"All character animations must use the common {ArtworkStates.DefaultFrameSize}px output size.");
        if (FrameDurationMs is < 16 or > 60000 || !Enum.IsDefined(LoopMode)) throw new InvalidDataException("Invalid duration or loop mode.");
        if (FrameOrder is null || FrameOrder.Length is < 1 or > 256 || FrameOrder.Any(f => f < 1 || f > Grid.Rows * Grid.Columns)) throw new InvalidDataException("Frame order contains an invalid one-based index.");
        if (Alignment is null || FrameOverrides is null || FrameOverrides.Any(f => f is null || f.Frame < 1 || f.Frame > Grid.Rows * Grid.Columns || f.DurationMs is < 16 or > 60000)
            || FrameOverrides.Select(f => f.Frame).Distinct().Count() != FrameOverrides.Length) throw new InvalidDataException("Invalid or duplicate frame override.");
        if (string.IsNullOrWhiteSpace(SourceFile) || Path.GetFileName(SourceFile) != SourceFile || SourceFile.Contains('\\') || SourceFile.Contains('/') || !SourceFile.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("sourceFile must be a PNG filename in its animation directory.");
    }
}
public sealed class GridSpec
{
    public int Columns { get; set; } = 1;
    public int Rows { get; set; } = 1;
    public int MarginLeft { get; set; }
    public int MarginTop { get; set; }
    public int MarginRight { get; set; }
    public int MarginBottom { get; set; }
    public int SpacingX { get; set; }
    public int SpacingY { get; set; }
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
}
public class Offset
{
    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
}
public sealed class CropRect
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
public sealed class FrameOverride : Offset
{
    public int Frame { get; set; }
    public CropRect? Crop { get; set; }
    public int? DurationMs { get; set; }
}

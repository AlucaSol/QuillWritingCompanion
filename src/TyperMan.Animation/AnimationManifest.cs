using System.Text.Json;
using System.Text.Json.Serialization;
namespace TyperMan.Animation;

public enum AnimationLoopMode { Loop, PingPong, Once, HoldLastFrame }
public sealed class AnimationManifest
{
    public int SchemaVersion { get; set; } = 1;
    public Dictionary<string, AnimationClip> Animations { get; set; } = new(StringComparer.Ordinal);
    public static JsonSerializerOptions Json { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true, WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
    public void Validate()
    {
        if (SchemaVersion != 1 || Animations is null) throw new InvalidDataException("Unsupported animation manifest.");
        foreach (var (state, clip) in Animations)
        {
            if (!ArtworkStates.All.Contains(state) || clip is null) throw new InvalidDataException("Invalid animation state.");
            clip.Validate();
        }
    }
}
public static class ArtworkStates
{
    public static readonly string[] All = ["Idle", "Typing", "SpeedTyping", "Sleeping", "SleepingTyping", "Resting", "Celebration"];
    public const int DefaultFrameSize = 256;
}
public sealed class AnimationClip
{
    public int FrameSize { get; set; } = ArtworkStates.DefaultFrameSize;
    public AnimationLoopMode LoopMode { get; set; }
    public List<AnimationFrame> Frames { get; set; } = [];
    public void Validate()
    {
        if (FrameSize is not (256 or 384 or 512) || !Enum.IsDefined(LoopMode) || Frames is null || Frames.Count is < 1 or > 256)
            throw new InvalidDataException("Invalid animation dimensions, loop mode or frame count.");
        foreach (var frame in Frames)
            if (frame is null || frame.DurationMs is < 16 or > 60000 || !ValidResource(frame.Resource))
                throw new InvalidDataException("Invalid animation frame resource or duration.");
        if(Frames.Select(f=>f.Resource).Distinct().Count()>16) throw new InvalidDataException("An animation may reference at most 16 unique processed frames.");
    }
    public static bool ValidResource(string? resource) => resource is not null && resource.StartsWith("Character/", StringComparison.Ordinal)
        && resource.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
        && !resource.Contains("..") && !resource.Contains('\\') && !resource.Contains(':')
        && resource.Split('/').All(s => s.Length > 0 && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.'));
}
public sealed class AnimationFrame
{
    public string Resource { get; set; } = "";
    public int DurationMs { get; set; } = 125;
}

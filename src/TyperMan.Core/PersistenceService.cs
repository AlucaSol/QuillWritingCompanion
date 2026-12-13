using System.Text.Json;
using System.Text.Json.Serialization;

namespace TyperMan.Core;

public sealed class PersistenceService(string directory)
{
    private bool _disabled;
    public void DisableSaving() => _disabled = true;
    public void DeleteApplicationData()
    {
        if (!_disabled) throw new InvalidOperationException("Saving must be stopped before reset.");
        string path = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar);
        if (!string.Equals(Path.GetFileName(path), "TyperMan", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Reset is restricted to a dedicated TyperMan directory.");
        if (!Directory.Exists(path)) return;
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Reset cannot follow a linked directory.");
        DeleteContents(path, path); Directory.Delete(path);
    }
    private static void DeleteContents(string root, string directory)
    {
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
        {
            string full = Path.GetFullPath(entry);
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("Invalid reset path.");
            var attributes = File.GetAttributes(full);
            if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Reset cannot follow linked entries.");
            if ((attributes & FileAttributes.Directory) != 0) { DeleteContents(root, full); Directory.Delete(full); }
            else File.Delete(full);
        }
    }
    private readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
    public string? LastError { get; private set; }

    public T Load<T>(string name, Func<T> fallback) where T : class
    {
        try
        {
            string path = Path.Combine(directory, name);
            if (!File.Exists(path)) return fallback();
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), _json) ?? fallback();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            LastError = "Some saved data could not be read. Safe defaults are in use.";
            return fallback();
        }
    }

    public bool Save<T>(string name, T value)
    {
        if (_disabled) return false;
        var path = Path.Combine(directory, name);
        var temporary = path + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, value, _json);
                stream.Flush(flushToDisk: true);
            }
            // Same-volume atomic rename; an interrupted save leaves the old file intact.
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
            LastError = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            LastError = "Progress could not be saved. Check access to the TyperMan data folder.";
            return false;
        }
    }

    public static void Sanitize(AppSettings settings, WritingProgress progress, List<Manuscript> library)
    {
        if (settings.SessionWordGoal < 1) settings.SessionWordGoal = GameplayConfig.WritingGoalSize;
        settings.TrackingEnabled &= settings.HasAcceptedTrackingNotice;
        progress.CurrentSessionWordCount = Math.Clamp(progress.CurrentSessionWordCount, 0, settings.SessionWordGoal);
        progress.LifetimeWordCount = Math.Max(progress.CurrentSessionWordCount, progress.LifetimeWordCount);
        progress.CompletedSessionCount = Math.Max(0, progress.CompletedSessionCount);
        library.RemoveAll(item => item is null || !Enum.IsDefined(item.Status));
        foreach (var item in library)
        {
            item.Title ??= "Untitled";
            item.Genre ??= "Fiction";
            if (item.Status == ManuscriptStatus.WorkInProgress) item.CompletedAt = item.PublishedAt = null;
        }
    }
}

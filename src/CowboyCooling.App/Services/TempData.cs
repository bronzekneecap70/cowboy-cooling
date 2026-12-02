using System.IO;
using System.Reflection;
using CowboyCooling.Core.Alerts;

namespace CowboyCooling.App.Services;

/// <summary>
/// Temperature data. The general ranges are built into the program (work offline). The exact limits per part model
/// are downloaded only when the program is Online, and kept in AppData so they also work later offline.
/// </summary>
public static class TempData
{
    public static ThresholdTable General { get; } = ThresholdTable.Parse(ReadEmbedded("data/temps/general.json"));

    private static readonly Dictionary<string, PartList> Lists = LoadCached();

    public static event Action? Changed;

    /// <summary>The downloaded list for a kind ("cpu", "gpu"), or null when nothing was downloaded yet.</summary>
    /// The maker's limit is for the graphics chip only, so the hot spot and the memory keep their general range.
    public static PartList? ListFor(string kind) => Lists.TryGetValue(kind, out var l) ? l : null;

    public static DateTime? DownloadedAt { get; private set; }

    /// <summary>Downloads the parts lists (the same files for every user). Does nothing when Offline.</summary>
    public static async Task UpdateAsync()
    {
        if (!Network.CanUse) return;
        try
        {
            using var manifest = System.Text.Json.JsonDocument.Parse(await Relay.GetAsync("/cc/data/manifest.json"));
            var dir = Path.Combine(AppData.Folder, "data");
            Directory.CreateDirectory(Path.Combine(dir, "temps", "parts"));
            foreach (var f in manifest.RootElement.GetProperty("files").EnumerateArray())
            {
                var path = f.GetString();
                if (path is null || !path.StartsWith("temps/parts/", StringComparison.Ordinal) || path.Contains("..")) continue;
                var json = await Relay.GetAsync("/cc/data/" + path);
                var list = PartList.Parse(json);   // refuse broken files before saving
                Lists[list.Kind] = list;
                File.WriteAllText(Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar)), json);
            }
            DownloadedAt = DateTime.Now;
            Changed?.Invoke();
        }
        catch (Exception ex) when (ex is RelayException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException or NullReferenceException)
        {
            // Keep the older data. The cards keep their tags, so the user can see which data is used.
            Log.Warn("Parts list download failed: " + ex.Message);
        }
    }

    private static Dictionary<string, PartList> LoadCached()
    {
        var result = new Dictionary<string, PartList>();
        try
        {
            var dir = Path.Combine(AppData.Folder, "data", "temps", "parts");
            if (!Directory.Exists(dir)) return result;
            foreach (var file in Directory.GetFiles(dir, "*.json"))
            {
                var list = PartList.Parse(File.ReadAllText(file));
                result[list.Kind] = list;
                DownloadedAt ??= File.GetLastWriteTime(file);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException) { }
        return result;
    }

    private static string ReadEmbedded(string name)
    {
        // On Windows the build can write folder names with '\' in the resource name.
        var assembly = Assembly.GetExecutingAssembly();
        var actual = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => string.Equals(n.Replace('\\', '/'), name, StringComparison.OrdinalIgnoreCase));
        using var stream = (actual is null ? null : assembly.GetManifestResourceStream(actual))
                           ?? throw new InvalidOperationException($"Missing built-in data: {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

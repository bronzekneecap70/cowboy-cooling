using System.IO;
using System.Text.Json;
using CowboyCooling.Core.History;

namespace CowboyCooling.App.Services;

/// <summary>History and rodeo reports, saved in %LOCALAPPDATA%\CowboyCooling on this PC only. Never sent.</summary>
public static class LocalStore
{
    /// <summary>
    /// JSON options for every local file. "Not set" values are NaN (for example the Watch strip position),
    /// and plain JSON cannot hold NaN, so they are written as "NaN". Without this, every save failed.
    /// </summary>
    public static readonly JsonSerializerOptions Json = new() { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    public static readonly JsonSerializerOptions JsonIndented = new(Json) { WriteIndented = true };

    private static string HistoryFile => Path.Combine(AppData.Folder, "history.json");
    private static string RodeoFile => Path.Combine(AppData.Folder, "rodeo.json");
    private static string RoundupFile => Path.Combine(AppData.Folder, "roundups.json");
    private static string DustFile => Path.Combine(AppData.Folder, "dust.json");
    private static string SnapshotFile => Path.Combine(AppData.Folder, "snapshots.json");
    private static string BadgeFile => Path.Combine(AppData.Folder, "badges.json");

    public static TempHistory LoadHistory() => Load<TempHistory>(HistoryFile) ?? new TempHistory();
    public static void SaveHistory(TempHistory h) => Save(HistoryFile, h);

    public static List<RodeoReport> LoadRodeos() => Load<List<RodeoReport>>(RodeoFile) ?? new List<RodeoReport>();
    public static void SaveRodeos(List<RodeoReport> list) => Save(RodeoFile, list.Take(50).ToList());

    public static RoundupBook LoadRoundups() => Load<RoundupBook>(RoundupFile) ?? new RoundupBook();
    public static void SaveRoundups(RoundupBook b) => Save(RoundupFile, b);

    public static DustWatch LoadDust() => Load<DustWatch>(DustFile) ?? new DustWatch();
    public static void SaveDust(DustWatch d) => Save(DustFile, d);

    public static List<Snapshot> LoadSnapshots() => Load<List<Snapshot>>(SnapshotFile) ?? new List<Snapshot>();
    public static void SaveSnapshots(List<Snapshot> list) => Save(SnapshotFile, list);

    public static BadgeBook LoadBadges() => Load<BadgeBook>(BadgeFile) ?? new BadgeBook();
    public static void SaveBadges(BadgeBook b) => Save(BadgeFile, b);

    private static T? Load<T>(string path) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static void Save<T>(string path, T value)
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Json));
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

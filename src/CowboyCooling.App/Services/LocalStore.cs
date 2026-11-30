using System.IO;
using System.Text.Json;
using CowboyCooling.Core.History;

namespace CowboyCooling.App.Services;

/// <summary>History and rodeo reports, saved in %LOCALAPPDATA%\CowboyCooling on this PC only. Never sent.</summary>
public static class LocalStore
{
    private static string HistoryFile => Path.Combine(AppData.Folder, "history.json");
    private static string RodeoFile => Path.Combine(AppData.Folder, "rodeo.json");

    public static TempHistory LoadHistory() => Load<TempHistory>(HistoryFile) ?? new TempHistory();
    public static void SaveHistory(TempHistory h) => Save(HistoryFile, h);

    public static List<RodeoReport> LoadRodeos() => Load<List<RodeoReport>>(RodeoFile) ?? new List<RodeoReport>();
    public static void SaveRodeos(List<RodeoReport> list) => Save(RodeoFile, list.Take(50).ToList());

    private static T? Load<T>(string path) where T : class
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path)) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static void Save<T>(string path, T value)
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value));
            File.Move(tmp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

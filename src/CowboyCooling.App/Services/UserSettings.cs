using System.IO;
using System.Text.Json;
using CowboyCooling.Core;

namespace CowboyCooling.App.Services;

/// <summary>The user's choices, in %LOCALAPPDATA%\CowboyCooling\settings.json. Stays on this PC.</summary>
public sealed class UserSettings
{
    public TempUnit Unit { get; set; } = TempUnit.Celsius;
    public int UpdateSeconds { get; set; } = 1;
    public bool AdminAsked { get; set; }
    /// <summary>The user agreed to admin rights once: start with admin rights every time (Windows still asks). Off in Settings > About.</summary>
    public bool StartWithAdmin { get; set; }
    public bool RodeoMode { get; set; } = true;
    public bool ShowMascot { get; set; } = true;
    public bool HolidayCostumes { get; set; } = true;
    /// <summary>Deputy says the Daily Roundup at the first start of a day. On by default.</summary>
    public bool DailyRoundup { get; set; } = true;
    /// <summary>8-bit alert sounds. Off by default (owner rule).</summary>
    public bool Sounds { get; set; }
    /// <summary>"windows" (follow Windows), "dark" or "light".</summary>
    public string ThemeMode { get; set; } = "windows";
    public bool WatchStrip { get; set; }
    public double WatchLeft { get; set; } = double.NaN;
    public double WatchTop { get; set; } = double.NaN;
    /// <summary>Part groups (CPU, Graphics Card, Storage) that the user opened on the Dashboard and on the Watch strip.</summary>
    public List<string> OpenGroups { get; set; } = new();
    public List<string> OpenStripGroups { get; set; } = new();

    /// <summary>Warning lines that the user set, per sensor kind ("cpu", "gpu", ...).</summary>
    public Dictionary<string, CowboyCooling.Core.Alerts.ThresholdSet> UserLines { get; set; } = new();

    /// <summary>The version whose "What's New" pop-up the user saw. Null on a PC that never ran 1.1 or later.</summary>
    public string? LastSeenVersion { get; set; }

    /// <summary>True when there was no settings file yet: the first start on this PC (no "What's New" then).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool FirstStart { get; private set; }

    private static string FilePath => Path.Combine(AppData.Folder, "settings.json");

    public static UserSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(FilePath), LocalStore.Json) ?? new UserSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        // 1.0 wrote settings.json only after a user action, but it always saved the history: a first start has neither.
        return new UserSettings { FirstStart = !File.Exists(FilePath) && !File.Exists(Path.Combine(AppData.Folder, "history.json")) };
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, LocalStore.JsonIndented));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

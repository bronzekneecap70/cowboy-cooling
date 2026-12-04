namespace CowboyCooling.Core.History;

/// <summary>The short report after a game session ("rodeo").</summary>
public sealed record RodeoReport(string Game, DateTime Start, DateTime End, List<RodeoPart> Parts)
{
    public TimeSpan Length => End - Start;
}

public sealed record RodeoPart(string Label, double MaxC, double AvgC, int HotSeconds);

/// <summary>
/// Rodeo mode: finds a running game by its program folder (local only, nothing is sent) and records the
/// temperatures of the main parts while it runs.
/// </summary>
public sealed class RodeoTracker
{
    /// <summary>Folders where game stores install games. A program inside one of them counts as a game.</summary>
    public static readonly string[] GameFolders =
    {
        @"\steamapps\common\",
        @"\epic games\",
        @"\riot games\",
        @"\gog galaxy\games\",
        @"\gog games\",
        @"\xboxgames\",
        @"\ea games\",
        @"\electronic arts\",
        @"\ubisoft game launcher\games\",
        @"\battle.net\",
        @"\rockstar games\",
        @"\call of duty\",
    };

    /// <summary>Launcher and helper programs that live in game folders but are not games.</summary>
    private static readonly string[] NotGames =
    {
        "steam", "steamwebhelper", "epicgameslauncher", "riotclientservices", "riotclientux", "galaxyclient",
        "eadesktop", "eabackgroundservice", "upc", "ubisoftconnect", "battle.net", "agent", "rockstarlauncher",
        "socialclubhelper", "crashreporter", "unrealcefsubprocess", "easyanticheat", "beservice", "vanguard",
        // Tools that are sold on Steam but are not games (they can run for hours).
        "lossless scaling", "losslessscaling", "lsfg", "wallpaper32", "wallpaper64", "wallpaperengine", "ui32",
        "vrmonitor", "vrserver", "vrcompositor", "vrdashboard", "vrstartup", "steamvr", "fpsmonitor", "msiafterburner",
        "obs64", "obs32", "soundpad", "voicemeeter",
    };

    public static bool IsGame(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return false;
        var p = exePath.Replace('/', '\\').ToLowerInvariant();
        if (!p.EndsWith(".exe", StringComparison.Ordinal)) return false;
        var name = System.IO.Path.GetFileNameWithoutExtension(p[(p.LastIndexOf('\\') + 1)..]);
        if (NotGames.Any(n => name.Equals(n, StringComparison.Ordinal) || name.StartsWith(n + "_", StringComparison.Ordinal))) return false;
        if (name.Contains("crash", StringComparison.Ordinal) || name.Contains("launcher", StringComparison.Ordinal)
            || name.Contains("setup", StringComparison.Ordinal) || name.Contains("redist", StringComparison.Ordinal)) return false;
        return GameFolders.Any(f => p.Contains(f, StringComparison.Ordinal));
    }

    /// <summary>A friendly game name from its program file ("eldenring.exe" gives "eldenring").</summary>
    public static string GameName(string exePath) => System.IO.Path.GetFileNameWithoutExtension(exePath.Replace('\\', '/').Split('/').Last());

    private readonly Dictionary<string, (double Max, double Sum, int N, int Hot)> _parts = new();
    private DateTime _last;

    /// <summary>The most seconds that one reading counts for (a longer gap is sleep, not play).</summary>
    public const double MaxStep = 10;

    /// <summary>A gap longer than this (for example sleep) ends the session.</summary>
    public static readonly TimeSpan MaxGap = TimeSpan.FromMinutes(1);

    /// <summary>The program path of the game, so a change to another game starts a new session.</summary>
    public string? Path { get; private set; }

    /// <summary>The time of the last reading.</summary>
    public DateTime Last => _last;

    public string? Game { get; private set; }
    public DateTime Start { get; private set; }
    public bool Running => Game is not null;

    public void Begin(string game, DateTime at, string? path = null)
    {
        Game = game; Path = path; Start = at; _last = at;
        _parts.Clear();
    }

    /// <summary>Adds one reading. hot = the part is at Hot or Danger level now.</summary>
    public void Add(string label, double tempC, bool hot, DateTime at, double secondsSinceLast)
    {
        if (!Running) return;
        // After sleep the gap can be hours: count at most 10 s per reading.
        secondsSinceLast = Math.Clamp(secondsSinceLast, 0, MaxStep);
        var e = _parts.TryGetValue(label, out var v) ? v : (Max: double.MinValue, Sum: 0, N: 0, Hot: 0);
        _parts[label] = (Math.Max(e.Max, tempC), e.Sum + tempC, e.N + 1, e.Hot + (hot ? (int)Math.Round(secondsSinceLast) : 0));
        _last = at;
    }

    /// <summary>Ends the session. Sessions shorter than 1 minute give no report.</summary>
    public RodeoReport? End(DateTime at)
    {
        if (!Running) return null;
        var game = Game!;
        Game = null; Path = null;
        if (at - Start < TimeSpan.FromMinutes(1) || _parts.Count == 0) return null;
        return new RodeoReport(game, Start, at,
            _parts.Select(p => new RodeoPart(p.Key, Math.Round(p.Value.Max, 1), Math.Round(p.Value.Sum / p.Value.N, 1), p.Value.Hot)).ToList());
    }
}

using System.IO;
using System.Text;

namespace CowboyCooling.App.Services;

/// <summary>
/// A small local log: errors and the main actions (start, theme, network, fans, stress test, rodeo).
/// One file per day in the program's data folder, kept for 7 days. Never sent, except when the user
/// ticks "Add the log" in Report a bug and sees the text first.
/// The user name, the PC name and the user folder are replaced before a line is written.
/// </summary>
public static class Log
{
    private const int KeepDays = 7;
    private static readonly object Gate = new();
    private static bool _cleaned;

    public static string Folder => Path.Combine(AppData.Folder, "logs");

    private static string TodayFile => Path.Combine(Folder, $"cowboy-cooling-{DateTime.Now:yyyy-MM-dd}.log");

    public static void Info(string message) => Write("INFO ", message);

    public static void Warn(string message) => Write("WARN ", message);

    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message}\n{ex}");

    /// <summary>The last lines of today's log (or the newest log), for a bug report.</summary>
    public static string LastLines(int count)
    {
        try
        {
            var file = Directory.Exists(Folder)
                ? new DirectoryInfo(Folder).GetFiles("cowboy-cooling-*.log").OrderByDescending(f => f.Name).FirstOrDefault()
                : null;
            if (file is null) return "";
            lock (Gate)
            {
                var lines = File.ReadAllLines(file.FullName);
                return string.Join("\n", lines.Skip(Math.Max(0, lines.Length - count)));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ""; }
    }

    /// <summary>Removes the user name, the PC name and the user folder from a line.</summary>
    public static string Clean(string text)
    {
        var sb = new StringBuilder(text);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (profile.Length > 3) sb.Replace(profile, "%USERPROFILE%");
        if (Environment.UserName.Length > 1) sb.Replace(Environment.UserName, "<user>");
        if (Environment.MachineName.Length > 1) sb.Replace(Environment.MachineName, "<pc>");
        return sb.ToString();
    }

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                if (!_cleaned) { _cleaned = true; DeleteOld(); }
                File.AppendAllText(TodayFile, $"{DateTime.Now:HH:mm:ss} {level} {Clean(message)}\n");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* a log must never stop the program */ }
    }

    private static void DeleteOld()
    {
        foreach (var f in new DirectoryInfo(Folder).GetFiles("cowboy-cooling-*.log"))
            if (f.LastWriteTime < DateTime.Now.AddDays(-KeepDays))
                try { f.Delete(); } catch (IOException) { }
    }
}

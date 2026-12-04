using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using CowboyCooling.Core.History;

namespace CowboyCooling.App.Services;

/// <summary>
/// Looks for a running game (Rodeo mode). Reads only local program paths. Sends nothing.
/// It asks Windows for the path with the smallest right (PROCESS_QUERY_LIMITED_INFORMATION). It never reads a
/// game's memory, so anti-cheat programs see nothing unusual.
/// </summary>
public static class GameWatcher
{
    private const uint QueryLimitedInformation = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref uint size);

    /// <summary>The program path of a running game, or null. Keeps "current" while it still runs. Call from a background thread.</summary>
    public static string? FindGame(string? current = null)
    {
        var games = FindGames();
        return current is not null && games.Contains(current, StringComparer.OrdinalIgnoreCase) ? current : games.FirstOrDefault();
    }

    /// <summary>The program paths of all running games (a game and its own launcher can both run).</summary>
    private static List<string> FindGames()
    {
        var list = new List<string>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                // Path first (cheap); the window check reads all desktop windows, so only for possible games.
                if (PathOf(p.Id) is not { } path || !RodeoTracker.IsGame(path)) continue;
                if (p.MainWindowHandle != IntPtr.Zero) list.Add(path); // games have a window
            }
            catch (InvalidOperationException) { } // the program closed
            finally { p.Dispose(); }
        }
        return list;
    }

    private static string? PathOf(int pid)
    {
        var handle = OpenProcess(QueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var size = 1024u;
            var sb = new StringBuilder((int)size);
            return QueryFullProcessImageName(handle, 0, sb, ref size) ? sb.ToString() : null;
        }
        finally { CloseHandle(handle); }
    }
}

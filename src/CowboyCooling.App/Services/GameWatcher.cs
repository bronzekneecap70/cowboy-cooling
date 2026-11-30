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

    /// <summary>The program path of a running game, or null. Call from a background thread.</summary>
    public static string? FindGame()
    {
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.MainWindowHandle == IntPtr.Zero) continue; // games have a window
                if (PathOf(p.Id) is { } path && RodeoTracker.IsGame(path)) return path;
            }
            catch (InvalidOperationException) { } // the program closed
            finally { p.Dispose(); }
        }
        return null;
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

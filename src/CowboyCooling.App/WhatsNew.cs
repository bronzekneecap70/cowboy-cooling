using System.Windows;
using CowboyCooling.App.Services;

namespace CowboyCooling.App;

/// <summary>
/// The "What's New" pop-up (owner rule 2026-12-04): after each update, one time, a short list of what changed.
/// Not at the first start on a PC (then everything is new), and not in test runs (pictures).
/// </summary>
public static class WhatsNew
{
    /// <summary>The notes for each version, newest first. Keep them short: one line per change.</summary>
    private static readonly (string Version, string[] Lines)[] Notes =
    {
        ("1.1.3", new[]
        {
            "Now built on .NET 10, Microsoft's current long-term version, so it gets Windows security fixes again (support for .NET 8 ended in November 2026).",
        }),
        ("1.1.2", new[]
        {
            "Safety fix: Install PawnIO now locks the downloaded setup file from the signature check until it starts, so no other program can swap it, and it checks the signer's name exactly.",
        }),
        ("1.1.1", new[]
        {
            "Intel CPUs: the warning lines now use the real temperature limit of the CPU. Before, some Intel PCs showed a false Danger.",
            "Fix My Cooling now checks the Graphics Card, not the graphics in the CPU.",
            "One missing sensor reading no longer drops a hot part to OK (the fans stay at full speed).",
            "Rodeo Mode: a game left open while the PC sleeps no longer counts the sleep as play time.",
            "Snapshots: the page shows the new snapshot at once, without a tab change.",
            "Smaller fixes: the update button works again after a failed update, PawnIO installed with admin rights offers a restart, and Report a Bug stays open until the report is sent.",
        }),
        ("1.1.0", new[]
        {
            "Rodeo Mode: I find your game on this PC, record the temperatures while you play, and show a short report after the game (Dashboard > Last Rodeo).",
            "Graphics Card stress test: a 3-minute load test that stops at once when a part gets Hot (My Parts > Graphics Card).",
            "Daily Roundup: one short note per day with the highest temperatures, alerts and game time (History > Daily Roundups).",
            "Dust Check: I watch for a slow rise in temperature over weeks, which often means dust in the PC (Alerts > Fix My Cooling).",
            "Four more Sheriff Badges to earn.",
            "This \"What's New\" pop-up after each update.",
        }),
    };

    /// <summary>The pop-up for this version, for the test pictures only.</summary>
    public static Window Preview(Window owner) =>
        MessageDialog.ShowLater(owner, $"What's New in Cowboy Cooling {ProgramUpdate.Current}", Text(Notes.SelectMany(n => n.Lines)));

    private static string Text(IEnumerable<string> lines) =>
        string.Join("\n", lines.Select(l => "• " + l)) + "\n\nThe full list is in the change log on the Cowboy Cooling GitHub page.";

    /// <summary>Shows the pop-up when this is the first start of a new version. Remembers that it was shown.</summary>
    public static void ShowIfNew(Window owner, UserSettings settings, bool testRun)
    {
        var current = ProgramUpdate.Current;
        if (settings.LastSeenVersion == current) return;
        var firstStart = settings.FirstStart && !ProgramUpdate.JustUpdated;
        var before = settings.LastSeenVersion; // null: the user came from 1.0.x
        settings.LastSeenVersion = current;
        if (testRun) return;
        settings.Save();
        if (firstStart) return;
        var lines = Notes.Where(n => CowboyCooling.Core.Versions.Compare(n.Version, current) <= 0
                && (before is null || CowboyCooling.Core.Versions.IsNewer(n.Version, before)))
            .SelectMany(n => n.Lines).ToList();
        if (lines.Count == 0) return;
        MessageDialog.ShowLater(owner, $"What's New in Cowboy Cooling {current}", Text(lines));
    }
}

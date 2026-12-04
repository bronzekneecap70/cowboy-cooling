using System.Windows;
using System.Windows.Controls;

namespace CowboyCooling.App;

/// <summary>
/// Features that are built but not yet tested on a real PC (owner 2026-12-01: "coming soon" in 1.0, on in the first
/// update after the public build). The data they need is still recorded on this PC, so they start with history.
/// </summary>
public static class ComingSoon
{
    /// <summary>True in 1.0: the GPU stress test, Rodeo Mode, the Daily Roundup and the Dust Check show "Coming soon".</summary>
    public static bool On { get; } = false;

    public static Border Card(string name, string what)
    {
        var body = new StackPanel();
        var tags = new WrapPanel();
        tags.Children.Add(Views.Tag("Coming soon", Views.Res("PeachBrush"), Views.Res("OutlineBrush"),
            "This feature is built and comes in the next update, after more testing."));
        body.Children.Add(tags);
        body.Children.Add(Views.Text(name, 16, "SandBrush", true));
        body.Children.Add(Views.Text(what, 13, "MutedBrush"));
        return Views.Card(body);
    }
}

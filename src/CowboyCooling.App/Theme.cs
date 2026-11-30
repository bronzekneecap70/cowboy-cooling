using System.IO;
using System.Windows;
using System.Windows.Media;

namespace CowboyCooling.App;

/// <summary>
/// Dark (Desert Night, default) and light (Desert Sand) colors. The brushes in App.xaml get new colors in place,
/// so every screen changes at once, without a restart.
/// </summary>
public static class Theme
{
    private static readonly Dictionary<string, string> Dark = new()
    {
        ["BgBrush"] = "#121826", ["SidebarBrush"] = "#172033", ["CardBrush"] = "#1E2A40", ["InputBrush"] = "#26344D",
        ["HoverBrush"] = "#2E3F5C", ["LineBrush"] = "#2E3F5C", ["TextBrush"] = "#EAF2F8", ["MutedBrush"] = "#9AABC2",
        ["AccentBrush"] = "#7FD3E6", ["SandBrush"] = "#E3C08D", ["LavenderBrush"] = "#A99BE0", ["OnAccentBrush"] = "#0E121E",
        ["BubbleBrush"] = "#F3F7FB",
        ["OkBrush"] = "#8ED1A8", ["WarmBrush"] = "#E9D27A", ["HotBrush"] = "#F0A060", ["DangerBrush"] = "#E0687C",
    };

    private static readonly Dictionary<string, string> Light = new()
    {
        ["BgBrush"] = "#E8CFA6", ["SidebarBrush"] = "#DDBF91", ["CardBrush"] = "#F5E6CC", ["InputBrush"] = "#FBF1DE",
        ["HoverBrush"] = "#EBD7B5", ["LineBrush"] = "#C49E6C", ["TextBrush"] = "#2B2118", ["MutedBrush"] = "#6B5238",
        ["AccentBrush"] = "#1C7A93", ["SandBrush"] = "#9A6526", ["LavenderBrush"] = "#6A57B0", ["OnAccentBrush"] = "#FFFFFF",
        ["BubbleBrush"] = "#FFF8EC",
        ["OkBrush"] = "#2C7F4F", ["WarmBrush"] = "#8F7208", ["HotBrush"] = "#B4561A", ["DangerBrush"] = "#B0334B",
    };

    /// <summary>"windows" (follow the Windows app color, default), "dark" or "light".</summary>
    public static bool IsLight(string mode) => mode switch
    {
        "light" => true,
        "dark" => false,
        _ => WindowsUsesLight(),
    };

    /// <summary>Reads the Windows "app mode" (light or dark). Read only; Cowboy Cooling never changes it.</summary>
    public static bool WindowsUsesLight()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 1;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return false; }
    }

    public static void Apply(bool light)
    {
        foreach (var (key, hex) in light ? Light : Dark)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            if (Application.Current.Resources[key] is SolidColorBrush { IsFrozen: false } brush) brush.Color = color;
            else Application.Current.Resources[key] = new SolidColorBrush(color);
        }
    }
}

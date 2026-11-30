using System.IO;
using System.Windows;
using System.Windows.Media;

namespace CowboyCooling.App;

/// <summary>
/// Dark ("Saloon night") and light ("Wanted poster") Wild West colors. The brushes in App.xaml get new colors in place,
/// so every screen changes at once, without a restart.
/// </summary>
public static class Theme
{
    private static readonly Dictionary<string, string> Dark = new()
    {
        ["BgBrush"] = "#1E1510", ["SidebarBrush"] = "#261A12", ["CardBrush"] = "#33241A", ["InputBrush"] = "#3E2C20",
        ["HoverBrush"] = "#4E3827", ["LineBrush"] = "#4E3827", ["TextBrush"] = "#F3E6CF", ["MutedBrush"] = "#BFA585",
        ["AccentBrush"] = "#D9783A", ["SandBrush"] = "#E0B35A", ["LavenderBrush"] = "#4FB3A9", ["OnAccentBrush"] = "#1E1510",
        ["BubbleBrush"] = "#FFF6E2", ["OutlineBrush"] = "#2A1A10",
        ["OkBrush"] = "#8CBF6A", ["WarmBrush"] = "#E0B35A", ["HotBrush"] = "#E57F3C", ["DangerBrush"] = "#D9534A",
    };

    private static readonly Dictionary<string, string> Light = new()
    {
        ["BgBrush"] = "#EAD9B5", ["SidebarBrush"] = "#E0CBA0", ["CardBrush"] = "#F7EDD6", ["InputBrush"] = "#FBF4E4",
        ["HoverBrush"] = "#EBDCBC", ["LineBrush"] = "#C4A574", ["TextBrush"] = "#3A2414", ["MutedBrush"] = "#6E5135",
        ["AccentBrush"] = "#A8481E", ["SandBrush"] = "#9A6B1C", ["LavenderBrush"] = "#1E7F78", ["OnAccentBrush"] = "#FFFFFF",
        ["BubbleBrush"] = "#FFF6E2", ["OutlineBrush"] = "#2A1A10",
        ["OkBrush"] = "#4E7D2E", ["WarmBrush"] = "#8C6A0A", ["HotBrush"] = "#B4561A", ["DangerBrush"] = "#A8322B",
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
        // Faint wood-plank lines behind the pages in the dark theme only.
        Application.Current.Resources["PlankOpacity"] = light ? 0.0 : 0.45;
    }
}

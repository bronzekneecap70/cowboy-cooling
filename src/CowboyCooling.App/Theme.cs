using System.IO;
using System.Windows;
using System.Windows.Media;

namespace CowboyCooling.App;

/// <summary>
/// Dark ("Turquoise night") and light ("Sagebrush day") desert colors. The brushes in App.xaml get new colors in place,
/// so every screen changes at once, without a restart.
/// </summary>
public static class Theme
{
    private static readonly Dictionary<string, string> Dark = new()
    {
        ["BgBrush"] = "#0F1F1E", ["SidebarBrush"] = "#132826", ["CardBrush"] = "#17302D", ["InputBrush"] = "#1E3B37",
        ["HoverBrush"] = "#2A4A44", ["LineBrush"] = "#2A4A44", ["TextBrush"] = "#EAF3EC", ["MutedBrush"] = "#9FBDB2",
        ["AccentBrush"] = "#3FC1B0", ["SandBrush"] = "#D9692B", ["LavenderBrush"] = "#9CC47A", ["OnAccentBrush"] = "#0B1716",
        ["BubbleBrush"] = "#F2FAF6", ["OutlineBrush"] = "#10221F", ["MesaBrush"] = "#173A35", ["PeachBrush"] = "#F2B48C", ["DesertSandBrush"] = "#E3C99A", ["OkBrush"] = "#7FCB8E",
        ["WarmBrush"] = "#E8C65A", ["HotBrush"] = "#F08A4B", ["DangerBrush"] = "#E85A5A",
    };

    private static readonly Dictionary<string, string> Light = new()
    {
        ["BgBrush"] = "#DCE8E0", ["SidebarBrush"] = "#CFE0D6", ["CardBrush"] = "#F4F9F5", ["InputBrush"] = "#FFFFFF",
        ["HoverBrush"] = "#E3EEE7", ["LineBrush"] = "#A9C3B6", ["TextBrush"] = "#12302B", ["MutedBrush"] = "#4C6B62",
        ["AccentBrush"] = "#127A6E", ["SandBrush"] = "#B8501C", ["LavenderBrush"] = "#4F7D35", ["OnAccentBrush"] = "#FFFFFF",
        ["BubbleBrush"] = "#FFFFFF", ["OutlineBrush"] = "#10221F", ["MesaBrush"] = "#CADBD1", ["PeachBrush"] = "#E9A57A", ["DesertSandBrush"] = "#CDAE72", ["OkBrush"] = "#2F7D45",
        ["WarmBrush"] = "#8A6D08", ["HotBrush"] = "#B5532A", ["DangerBrush"] = "#B23A3A",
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

    /// <summary>
    /// Puts a NEW brush in each resource slot. All XAML uses DynamicResource, so every screen changes at once.
    /// Brushes are never changed in place: a brush in use can be frozen or shared, and changing it then throws.
    /// </summary>
    public static void Apply(bool light)
    {
        var resources = Application.Current.Resources;
        foreach (var (key, hex) in light ? Light : Dark)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            resources[key] = brush;
        }
        resources["MoonVisibility"] = light ? Visibility.Collapsed : Visibility.Visible;
        resources["SunVisibility"] = light ? Visibility.Visible : Visibility.Collapsed;
    }
}

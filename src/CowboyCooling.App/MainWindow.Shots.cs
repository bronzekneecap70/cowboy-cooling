using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CowboyCooling.App.Services;
using CowboyCooling.Core;

namespace CowboyCooling.App;

/// <summary>
/// Layout check for test builds: "--layout-shots=&lt;folder&gt;" opens the program, saves pictures of the
/// Dashboard and Settings at three window sizes (windowed, full screen horizontal, vertical) and the Watch strip, and closes.
/// Nothing is sent. The pictures show only this program's window.
/// </summary>
public partial class MainWindow
{
    private static string? ShotsFolder =>
        Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--layout-shots=", StringComparison.OrdinalIgnoreCase))?["--layout-shots=".Length..].Trim('"');

    private bool ShotsMode => ShotsFolder is not null;

    private async Task TakeLayoutShotsAsync()
    {
        var folder = Path.GetFullPath(ShotsFolder!.TrimEnd('\\', '"'));
        Directory.CreateDirectory(folder);
        Log.Info("Layout shots start");
        await Task.Delay(TimeSpan.FromSeconds(5)); // sensors, ride-in and first values
        var area = SystemParameters.WorkArea;
        var sizes = new (string Name, Action Apply)[]
        {
            ("1-windowed", () => { WindowState = WindowState.Normal; Width = Math.Min(1280, area.Width); Height = Math.Min(820, area.Height); }),
            ("2-full-screen", () => { WindowState = WindowState.Maximized; }),
            ("3-vertical", () => { WindowState = WindowState.Normal; Height = area.Height; Width = Math.Max(MinWidth, Math.Round(area.Height * 9 / 16)); Top = area.Top; }),
        };
        var pages = new[] { "Dashboard", "Settings" };
        foreach (var (name, apply) in sizes)
        {
            apply();
            foreach (var page in pages)
            {
                if (page == "Settings") OnSettings(this, new RoutedEventArgs());
                else ShowDashboardForShot();
                await Task.Delay(1200);
                Save(Path.Combine(folder, $"{name}-{page.ToLowerInvariant()}.png"), this);
            }
        }
        // The Dashboard with every group open (windowed), then the Watch strip closed and open.
        var openDash = _settings.OpenGroups.ToList();
        var openStrip = _settings.OpenStripGroups.ToList();
        var all = Groups().Where(g => g.More.Count > 0).Select(g => g.Id).ToList();
        sizes[0].Apply();
        _settings.OpenGroups = all.ToList();
        ShowDashboardForShot();
        await Task.Delay(1200);
        Save(Path.Combine(folder, "1-windowed-dashboard-open.png"), this);

        var hadStrip = _strip is not null;
        _settings.OpenStripGroups = new List<string>();
        ToggleStrip(true);
        await Task.Delay(1500);
        if (_strip is { } strip) Save(Path.Combine(folder, "4-watch-strip.png"), strip);
        _settings.OpenStripGroups = all.ToList();
        Evaluate();
        await Task.Delay(1200);
        if (_strip is { } strip2) Save(Path.Combine(folder, "4-watch-strip-open.png"), strip2);
        // The new pages of this build (windowed).
        foreach (var (page, sub, file) in new[]
        {
            ("Dashboard", "Last Rodeo", "5-last-rodeo"), ("History", "Rodeo Sessions", "5-rodeo-sessions"), ("Settings", "Rodeo Mode", "5-settings-rodeo"),
            ("My Parts", "Graphics Card", "5-stress-test"), ("History", "Daily Roundups", "5-daily-roundups"), ("Alerts", "Fix My Cooling", "5-dust-check"),
            ("Dashboard", "Sheriff Badges", "5-badges"), ("Settings", "Mascot and Sounds", "5-settings-mascot"),
        })
        {
            ShowForShot(page, sub);
            await Task.Delay(1200);
            Save(Path.Combine(folder, file + ".png"), this);
        }
        // The "What's New" pop-up, for the picture only (the user's settings are not changed).
        var news = WhatsNew.Preview(this);
        await Task.Delay(1200);
        Save(Path.Combine(folder, "5-whats-new.png"), news);
        news.Close();
        // Light theme ("Sagebrush day") and one holiday costume, for the picture only: no setting is saved,
        // and nothing on the PC changes (the holiday comes from a preview, not from the clock).
        var wasLight = Theme.IsLight(_settings.ThemeMode);
        Theme.Apply(true);
        foreach (var (page, sub, file) in new[] { ("Dashboard", "Overview", "6-light-dashboard"), ("Settings", "Display", "6-light-settings") })
        {
            ShowForShot(page, sub);
            await Task.Delay(1200);
            Save(Path.Combine(folder, file + ".png"), this);
        }
        Theme.Apply(wasLight);
        HolidayCostume.Preview(Holiday.Christmas);
        ShowForShot("Dashboard", "Overview");
        await Task.Delay(1500);
        Save(Path.Combine(folder, "7-holiday-christmas.png"), this);
        Theme.Apply(true);
        RenderSelected();
        await Task.Delay(1200);
        Save(Path.Combine(folder, "7-holiday-christmas-light.png"), this);
        Theme.Apply(wasLight);
        HolidayCostume.Preview(null);
        _settings.OpenGroups = openDash;
        _settings.OpenStripGroups = openStrip;
        if (!hadStrip) ToggleStrip(false);
        _settings.Save();
        Log.Info("Layout shots saved");
        Close();
    }

    private void ShowForShot(string page, string sub)
    {
        if (page == "Settings") OnSettings(this, new RoutedEventArgs());
        else
        {
            if (Nav.Children.OfType<RadioButton>().FirstOrDefault(r => r.Content is TextBlock { Text: var t } && t == page) is { } button) button.IsChecked = true;
            ShowPage(Pages.All.First(p => p.Name == page), sayHello: false);
        }
        SubTabs.SelectedItem = SubTabs.Items.OfType<TabItem>().FirstOrDefault(t => t.Tag is SubPage s && s.Name == sub) ?? SubTabs.SelectedItem;
        RenderSelected();
    }

    private void ShowDashboardForShot()
    {
        if (Nav.Children.OfType<RadioButton>().FirstOrDefault() is { } first) first.IsChecked = true;
        ShowPage(Pages.All.First(p => p.Name == "Dashboard"), sayHello: false);
    }

    private static void Save(string path, Window window)
    {
        try
        {
            window.UpdateLayout();
            var w = window.ActualWidth; var h = window.ActualHeight;
            var dpi = VisualTreeHelper.GetDpi(window);
            var target = window.Content as Visual ?? window;
            var size = target is FrameworkElement fe && fe.ActualWidth > 0 ? new Size(fe.ActualWidth, fe.ActualHeight) : new Size(w, h);
            var bmp = new RenderTargetBitmap(Math.Max(1, (int)(size.Width * dpi.DpiScaleX)), Math.Max(1, (int)(size.Height * dpi.DpiScaleY)),
                dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            bmp.Render(target);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using (var file = File.Create(path)) png.Save(file);
            Log.Info($"Layout shot: {Path.GetFileName(path)} {(int)size.Width}x{(int)size.Height}");
        }
        catch (Exception ex)
        {
            Log.Error("Layout shot failed: " + Path.GetFileName(path), ex);
        }
    }
}

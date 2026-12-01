using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CowboyCooling.App.Services;

namespace CowboyCooling.App;

/// <summary>
/// Layout check for test builds: "--layout-shots=&lt;folder&gt;" opens the program, saves pictures of the
/// Dashboard and Settings at three window sizes (windowed, full screen horizontal, vertical), and closes.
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
                else if (Nav.Children.OfType<RadioButton>().FirstOrDefault() is { } first) { first.IsChecked = false; first.IsChecked = true; }
                await Task.Delay(1200);
                Save(Path.Combine(folder, $"{name}-{page.ToLowerInvariant()}.png"));
            }
        }
        Log.Info("Layout shots saved");
        Close();
    }

    private void Save(string path)
    {
        try
        {
            UpdateLayout();
            var w = ActualWidth; var h = ActualHeight;
            var dpi = VisualTreeHelper.GetDpi(this);
            var target = Content as Visual ?? this;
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

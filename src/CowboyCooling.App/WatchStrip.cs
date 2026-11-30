using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;

namespace CowboyCooling.App;

/// <summary>
/// A thin window, always on top, that shows only the live temperatures. It reads nothing itself:
/// the main window gives it the values on each tick. Drag to move, right-click to close.
/// </summary>
public sealed class WatchStrip : Window
{
    private readonly UserSettings _settings;
    private readonly WrapPanel _row = new() { Margin = new Thickness(8, 6, 8, 6) };

    public WatchStrip(UserSettings settings)
    {
        _settings = settings;
        Title = "Cowboy Cooling - Watch strip";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        Topmost = true;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.Height;
        Width = 520;
        MinWidth = 140;
        SetResourceReference(BackgroundProperty, "SidebarBrush");
        SetResourceReference(BorderBrushProperty, "LineBrush");
        BorderThickness = new Thickness(1);
        ToolTip = "Watch strip: live temperatures only. Drag to move. Right-click to close.";
        Content = _row;
        if (!double.IsNaN(settings.WatchLeft) && !double.IsNaN(settings.WatchTop))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = settings.WatchLeft; Top = settings.WatchTop;
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        MouseRightButtonUp += (_, _) => Close();
        LocationChanged += (_, _) => { _settings.WatchLeft = Left; _settings.WatchTop = Top; };
        Closing += (_, _) => _settings.Save();
        _row.Children.Add(Views.Text("Waiting for values...", 12, "MutedBrush"));
    }

    public void Show(IReadOnlyList<(string Name, double TempC, AlertLevel Level)> parts, TempUnit unit)
    {
        _row.Children.Clear();
        if (parts.Count == 0) { _row.Children.Add(Views.Text("No temperatures yet.", 12, "MutedBrush")); return; }
        foreach (var (name, t, level) in parts)
        {
            var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 14, 2) };
            item.Children.Add(Views.Text(name + " ", 12, "MutedBrush"));
            var value = Views.Text(Temperature.Format(t, unit), 16, "TextBrush", true);
            value.Foreground = Views.LevelBrush(level);
            value.ToolTip = AlertLevelText.Word(level) + ": " + AlertLevelText.Explain(level);
            item.Children.Add(value);
            _row.Children.Add(item);
        }
    }
}

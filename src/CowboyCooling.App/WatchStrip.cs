using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using CowboyCooling.App.Controls;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;

namespace CowboyCooling.App;

/// <summary>
/// A small window, always on top, that shows only the live temperatures. It reads nothing itself:
/// the main window gives it the values on each tick. Drag to move, X (or right-click) to close.
/// Along the bottom runs a short trail: tumbleweeds roll by and Deputy rides Chilly Filly, so the user
/// can see at a glance that the strip is alive. The "live" dot blinks on each new reading.
/// </summary>
public sealed class WatchStrip : Window
{
    private const double TrailHeight = 150;

    private readonly UserSettings _settings;
    private readonly WrapPanel _tiles = new() { Margin = new Thickness(12, 4, 4, 2) };
    private readonly Ellipse _liveDot = new() { Width = 8, Height = 8, Margin = new Thickness(10, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Canvas _trail = new() { Height = TrailHeight, ClipToBounds = true };
    private readonly PixelSprite _rider = new() { Frame = "ride0", Scale = 2 };
    private readonly List<(PixelSprite Sprite, double Speed, double Phase)> _weeds = new();
    private readonly List<(PixelSprite Sprite, double At)> _cacti = new();
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DateTime _start = DateTime.Now;
    private double _riderX = double.NaN;

    public WatchStrip(UserSettings settings)
    {
        _settings = settings;
        Title = "Cowboy Cooling - Watch Strip";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResizeWithGrip;
        Topmost = true;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.Height;
        Width = 560;
        MinWidth = 300;
        SetResourceReference(BackgroundProperty, "BgBrush");
        SetResourceReference(BorderBrushProperty, "LineBrush");
        BorderThickness = new Thickness(1);
        // Use the saved place only when it is still on a screen (a second monitor can be gone now).
        var onScreen = settings.WatchLeft >= SystemParameters.VirtualScreenLeft - 100
            && settings.WatchLeft <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100
            && settings.WatchTop >= SystemParameters.VirtualScreenTop
            && settings.WatchTop <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40;
        if (!double.IsNaN(settings.WatchLeft) && !double.IsNaN(settings.WatchTop) && onScreen)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = settings.WatchLeft; Top = settings.WatchTop;
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;

        Content = BuildLayout();
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        MouseRightButtonUp += (_, _) => Close();
        LocationChanged += (_, _) => { _settings.WatchLeft = Left; _settings.WatchTop = Top; };
        Closing += (_, _) => _settings.Save();
        Closed += (_, _) => _clock.Stop();
        _trail.SizeChanged += (_, _) => PlaceCacti();
        _clock.Tick += (_, _) => Animate();
        Loaded += (_, _) => _clock.Start();
        _tiles.Children.Add(Views.Text("Waiting for values...", 13, "MutedBrush"));
    }

    private UIElement BuildLayout()
    {
        var root = new DockPanel();
        root.SetResourceReference(Panel.BackgroundProperty, "BgBrush"); // also gives the layout picture its background

        // Family top stripe: turquoise, burnt orange, peach, sand.
        var stripe = new UniformGrid { Columns = 4, Height = 4 };
        foreach (var c in new[] { "#3FC1B0", "#D9692B", "#F2B48C", "#E3C99A" })
            stripe.Children.Add(new Rectangle { Fill = (Brush)new BrushConverter().ConvertFromString(c)! });
        DockPanel.SetDock(stripe, Dock.Top);
        root.Children.Add(stripe);

        // Header: name, live dot, close X.
        var header = new DockPanel { Margin = new Thickness(12, 6, 6, 2), LastChildFill = false };
        var close = new Button
        {
            Content = "✕",
            Style = (Style)Application.Current.FindResource("GhostButton"),
            Padding = new Thickness(9, 2, 9, 3),
            FontSize = 13,
            ToolTip = "Close the Watch Strip. Open it again from the sidebar.",
            Cursor = Cursors.Hand,
        };
        System.Windows.Automation.AutomationProperties.SetName(close, "Close the Watch Strip");
        close.Click += (_, _) => Close();
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var title = new TextBlock { Text = "Watch Strip", FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Style = (Style)Application.Current.FindResource("TitleText") };
        header.Children.Add(title);
        _liveDot.SetResourceReference(Shape.FillProperty, "OkBrush");
        header.Children.Add(_liveDot);
        var live = Views.Text("live", 11, "MutedBrush");
        live.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(live);
        header.ToolTip = "The dot blinks each time new temperatures come in. Drag the strip to move it.";
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        // The trail along the bottom: sand ground, cacti, tumbleweeds and the rider.
        BuildTrail();
        DockPanel.SetDock(_trail, Dock.Bottom);
        root.Children.Add(_trail);

        root.Children.Add(_tiles);
        return root;
    }

    private void BuildTrail()
    {
        var ground = new Rectangle { Height = 4 };
        ground.SetResourceReference(Shape.FillProperty, "SandBrush");
        Canvas.SetBottom(ground, 6); Canvas.SetLeft(ground, 0);
        ground.Width = 4000;
        var under = new Rectangle { Height = 6, Width = 4000 };
        under.SetResourceReference(Shape.FillProperty, "MesaBrush");
        Canvas.SetBottom(under, 0);
        _trail.Children.Add(under);
        _trail.Children.Add(ground);

        foreach (var at in new[] { 0.18, 0.72 })
        {
            var cactus = new PixelSprite { Frame = "cactus", Scale = 3 };
            Canvas.SetBottom(cactus, 9);
            _trail.Children.Add(cactus);
            _cacti.Add((cactus, at));
        }
        foreach (var (speed, phase) in new[] { (70.0, 0.0), (95.0, 0.55) })
        {
            var weed = new PixelSprite { Frame = "tumble0", Scale = 3 };
            _trail.Children.Add(weed);
            _weeds.Add((weed, speed, phase));
        }
        Canvas.SetBottom(_rider, 7);
        _trail.Children.Add(_rider);
        _trail.ToolTip = "Deputy and Chilly Filly ride the trail while the strip runs. If they stop, the strip has stopped.";
    }

    private void PlaceCacti()
    {
        foreach (var (sprite, at) in _cacti)
            Canvas.SetLeft(sprite, Math.Round(_trail.ActualWidth * at));
    }

    /// <summary>Moves the trail one step. Everything travels left, with the wind.</summary>
    private void Animate()
    {
        var w = _trail.ActualWidth;
        if (w <= 0) return;
        var t = (DateTime.Now - _start).TotalSeconds;

        foreach (var (sprite, speed, phase) in _weeds)
        {
            var span = w + 90;
            var x = w + 45 - ((t * speed + phase * span) % span);
            var hop = Math.Abs(Math.Sin(t * speed / 18 + phase * 7)) * 22;
            Canvas.SetLeft(sprite, Math.Round(x));
            Canvas.SetBottom(sprite, Math.Round(9 + hop));
            sprite.Frame = "tumble" + (int)(t * speed / 12 % 4);
        }

        // The rider trots slowly; at the left edge he comes back in on the right.
        if (double.IsNaN(_riderX)) _riderX = w * 0.55;
        _riderX -= 1.6;
        if (_riderX < -110) _riderX = w + 10;
        Canvas.SetLeft(_rider, Math.Round(_riderX));
        _rider.Frame = (int)(t * 6) % 2 == 0 ? "ride0" : "ride1";
    }

    private IReadOnlyList<StripGroup> _groups = Array.Empty<StripGroup>();
    private TempUnit _unit;

    public void Show(IReadOnlyList<StripGroup> groups, TempUnit unit)
    {
        _groups = groups; _unit = unit;
        Blink(groups.SelectMany(g => g.More.Append(g.Head)).Select(i => i.Level).DefaultIfEmpty(AlertLevel.Ok).Max());
        Render();
    }

    /// <summary>One tile per group; an open group's other parts follow right after it.</summary>
    private void Render()
    {
        _tiles.Children.Clear();
        if (_groups.Count == 0) { _tiles.Children.Add(Views.Text("No temperatures yet.", 13, "MutedBrush")); return; }
        foreach (var group in _groups)
        {
            var open = _settings.OpenStripGroups.Contains(group.Id);
            _tiles.Children.Add(Tile(group.Head, group.StatusOnly, group.More.Count > 0 ? (open ? "▾" : "▸") : null, group.Id));
            if (open)
                foreach (var item in group.More) _tiles.Children.Add(Tile(item, false, null, null, inner: true));
        }
    }

    private Border Tile(StripItem item, bool statusOnly, string? arrow, string? groupId, bool inner = false)
    {
        var brush = Views.LevelBrush(item.Level);
        var stack = new StackPanel();
        var name = Views.Text(arrow is null ? item.Name : $"{item.Name}  {arrow}", 11, "MutedBrush");
        name.TextWrapping = TextWrapping.NoWrap;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(name);
        var shown = statusOnly ? $"{Views.LevelIcon(item.Level)} {AlertLevelText.Word(item.Level)}"
            : item.TempC is { } t ? $"{Views.LevelIcon(item.Level)} {Temperature.Format(t, _unit)}" : "–";
        var value = Views.Text(shown, 20, "TextBrush", true);
        value.Foreground = item.TempC is null && !statusOnly ? Views.Res("MutedBrush") : brush;
        stack.Children.Add(value);
        var tile = new Border
        {
            Child = stack,
            Background = Views.Res(inner ? "InputBrush" : "CardBrush"),
            BorderBrush = brush,
            BorderThickness = new Thickness(0, 0, 0, 3),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 5, 12, 5),
            Margin = new Thickness(0, 0, 8, 8),
            Width = 176, // every tile the same size (owner 2026-12-01)
            ToolTip = statusOnly ? $"Storage: {AlertLevelText.Word(item.Level)}. Click to show every drive."
                : $"{item.Name}: {AlertLevelText.Word(item.Level)}. {AlertLevelText.Explain(item.Level)}" + (arrow is null ? "" : " Click to show or hide the other parts."),
        };
        if (groupId is not null && arrow is not null)
        {
            tile.Cursor = Cursors.Hand;
            tile.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true; // a click, not a drag of the strip
                if (!_settings.OpenStripGroups.Remove(groupId)) _settings.OpenStripGroups.Add(groupId);
                _settings.Save();
                Render();
            };
        }
        return tile;
    }

    /// <summary>The live dot lights up in the level color and fades, once per new reading.</summary>
    private void Blink(AlertLevel worst)
    {
        _liveDot.Fill = Views.LevelBrush(worst);
        _liveDot.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(1400)));
    }
}

/// <summary>One value on the Watch strip. TempC is null when the part reports none.</summary>
public sealed record StripItem(string Name, double? TempC, AlertLevel Level);

/// <summary>A group on the Watch strip (CPU, Graphics Card, Storage). StatusOnly: the head shows the level, not a temperature.</summary>
public sealed record StripGroup(string Id, StripItem Head, IReadOnlyList<StripItem> More, bool StatusOnly);

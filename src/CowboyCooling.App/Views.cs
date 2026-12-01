using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.Sensors;
using ValueType = CowboyCooling.Core.Sensors.ValueType;

namespace CowboyCooling.App;

/// <summary>Small builders for the page content. Every tag has a hover explanation.</summary>
public static class Views
{
    public static Brush Res(string key) => (Brush)Application.Current.FindResource(key);

    public static Brush LevelBrush(AlertLevel l) => Res(l switch
    {
        AlertLevel.Ok => "OkBrush",
        AlertLevel.Warm => "WarmBrush",
        AlertLevel.Hot => "HotBrush",
        _ => "DangerBrush",
    });

    /// <summary>Level icon + word, never color alone.</summary>
    public static string LevelIcon(AlertLevel l) => l switch
    {
        AlertLevel.Ok => "✓",
        AlertLevel.Warm => "▲",
        AlertLevel.Hot => "▲▲",
        _ => "!",
    };

    public static Border Tag(string text, Brush background, Brush foreground, string tip) => new()
    {
        Background = background,
        CornerRadius = new CornerRadius(9),
        Padding = new Thickness(9, 2, 9, 2),
        Margin = new Thickness(0, 0, 6, 4),
        ToolTip = tip,
        Child = new TextBlock { Text = text, Foreground = foreground, FontSize = 12, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.NoWrap },
    };

    public static Border LevelTag(AlertLevel l) =>
        Tag($"{LevelIcon(l)} {AlertLevelText.Word(l)}", LevelBrush(l), Res("OnAccentBrush"), AlertLevelText.Explain(l));

    public static Border SourceTag(LimitSource s, string? tip = null) =>
        Tag(LimitSourceText.Tag(s), s == LimitSource.GeneralEstimate ? Res("InputBrush") : Res("HoverBrush"),
            s == LimitSource.GeneralEstimate ? Res("SandBrush") : Res("AccentBrush"), tip ?? LimitSourceText.Explain(s));

    public static Border Card(UIElement child, double width = double.NaN) => new()
    {
        Style = (Style)Application.Current.FindResource("Card"),
        Child = WithNails(child),
        Width = width,
        Margin = new Thickness(0, 0, 12, 12),
        VerticalAlignment = VerticalAlignment.Top,
    };

    /// <summary>Four small nail dots in the corners of a card (a plank nailed to a fence).</summary>
    private static UIElement WithNails(UIElement child)
    {
        var grid = new Grid();
        grid.Children.Add(child);
        foreach (var (h, v) in new[] { (HorizontalAlignment.Left, VerticalAlignment.Top), (HorizontalAlignment.Right, VerticalAlignment.Top),
                                       (HorizontalAlignment.Left, VerticalAlignment.Bottom), (HorizontalAlignment.Right, VerticalAlignment.Bottom) })
        {
            var nail = new System.Windows.Shapes.Rectangle { Width = 4, Height = 4, HorizontalAlignment = h, VerticalAlignment = v, Margin = new Thickness(-11), IsHitTestVisible = false };
            nail.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "LineBrush");
            grid.Children.Add(nail);
        }
        return grid;
    }

    public static TextBlock Text(string s, double size = 13, string brush = "TextBrush", bool bold = false) => new()
    {
        Text = s,
        FontSize = size,
        Foreground = Res(brush),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
    };

    public static UIElement Note(string s) => Card(Text(s, 13, "MutedBrush"));

    /// <summary>A round ⓘ button that opens an explanation with the fix (for missing values).</summary>
    public static Button InfoButton(string tip)
    {
        var b = new Button
        {
            Width = 22, Height = 22, Margin = new Thickness(8, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = tip,
            VerticalAlignment = VerticalAlignment.Top, Focusable = true,
        };
        b.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
            "<Border CornerRadius='11' BorderThickness='1.5' BorderBrush='{DynamicResource AccentBrush}' Background='{DynamicResource InputBrush}'>" +
            "<TextBlock Text='i' FontWeight='Bold' FontStyle='Italic' FontSize='13' Foreground='{DynamicResource AccentBrush}' HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
            "</Border></ControlTemplate>");
        System.Windows.Automation.AutomationProperties.SetName(b, "More information");
        return b;
    }

    /// <summary>A short note with an ⓘ mark. The longer text shows on hover, so the page stays short.</summary>
    public static UIElement Note(string s, string more)
    {
        var row = new DockPanel();
        var mark = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Margin = new Thickness(8, 0, 0, 0), BorderThickness = new Thickness(1.5), BorderBrush = Res("AccentBrush"),
            VerticalAlignment = VerticalAlignment.Top, Background = Res("InputBrush"), Cursor = System.Windows.Input.Cursors.Help,
            ToolTip = new TextBlock { Text = more, MaxWidth = 360, TextWrapping = TextWrapping.Wrap },
            Child = new TextBlock { Text = "i", FontSize = 12, FontWeight = FontWeights.Bold, FontStyle = FontStyles.Italic, Foreground = Res("AccentBrush"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        System.Windows.Controls.ToolTipService.SetInitialShowDelay(mark, 150);
        DockPanel.SetDock(mark, Dock.Right);
        row.Children.Add(mark);
        row.Children.Add(Text(s, 13, "MutedBrush"));
        return Card(row);
    }

    /// <summary>A 60-second line of the last values (no axis: it only shows the trend).</summary>
    public static UIElement Spark(IReadOnlyList<double> values, Brush stroke)
    {
        var line = new Polyline { Stroke = stroke, StrokeThickness = 2, Height = 34, Width = 220, Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left };
        if (values.Count >= 2)
        {
            var min = values.Min() - 2; var max = values.Max() + 2;
            for (var i = 0; i < values.Count; i++)
                line.Points.Add(new Point(i * 220.0 / 59, 32 - (values[i] - min) / (max - min) * 30));
        }
        return line;
    }

    /// <summary>A history graph: the highest temperature per slot, with the Hot and Danger lines dashed.</summary>
    public static UIElement Chart(IReadOnlyList<CowboyCooling.Core.History.HistoryPoint> points, ThresholdSet lines, TempUnit unit, string timeFormat, double h = 160)
    {
        const double w = 620;
        var canvas = new Canvas { Width = w + 60, Height = h + 24, ClipToBounds = true };
        if (points.Count == 0) return Text("No values yet.", 12, "MutedBrush");
        var lo = Math.Min(points.Min(p => p.AvgC), lines.Warm) - 5;
        var hi = Math.Max(points.Max(p => p.MaxC), lines.Danger) + 3;
        double Y(double c) => h - (c - lo) / (hi - lo) * h;
        void HLine(double c, string brush, string label)
        {
            var l = new Line { X1 = 50, X2 = 50 + w, Y1 = Y(c), Y2 = Y(c), Stroke = Res(brush), StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 4 } };
            canvas.Children.Add(l);
            var t = Text(label + " " + Temperature.Format(c, unit), 10, brush);
            Canvas.SetLeft(t, 0); Canvas.SetTop(t, Y(c) - 7);
            canvas.Children.Add(t);
        }
        HLine(lines.Danger, "DangerBrush", "Danger");
        HLine(lines.Hot, "HotBrush", "Hot");
        var max = new Polyline { Stroke = Res("AccentBrush"), StrokeThickness = 2 };
        var n = Math.Max(1, points.Count - 1);
        for (var i = 0; i < points.Count; i++) max.Points.Add(new Point(50 + i * w / n, Y(points[i].MaxC)));
        canvas.Children.Add(max);
        var first = Text(points[0].Start.ToString(timeFormat), 10, "MutedBrush");
        Canvas.SetLeft(first, 50); Canvas.SetTop(first, h + 6); canvas.Children.Add(first);
        var last = Text(points[^1].Start.ToString(timeFormat), 10, "MutedBrush");
        Canvas.SetLeft(last, w - 10); Canvas.SetTop(last, h + 6); canvas.Children.Add(last);
        return canvas;
    }

    public static string Format(SensorReading r, double? v, TempUnit unit) => v is not { } x ? "–" : r.Type switch
    {
        ValueType.Temperature => Temperature.Format(x, unit),
        ValueType.Load => $"{x:0} %",
        ValueType.Clock => $"{x:0} MHz",
        ValueType.Fan => $"{x:0} RPM",
        ValueType.Power => $"{x:0.0} W",
        ValueType.Voltage => $"{x:0.000} V",
        ValueType.Data => $"{x:0.0} GB",
        ValueType.Level => $"{x:0} %",
        _ => $"{x:0.##}",
    };

    /// <summary>A table: one row per sensor (name, now, lowest, highest).</summary>
    public static UIElement SensorTable(IEnumerable<SensorReading> rows, TempUnit unit)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 160 });
        for (var i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        void Add(int row, int col, string text, string brush, bool bold = false)
        {
            var t = Text(text, 13, brush, bold);
            t.Margin = new Thickness(0, 3, 8, 3);
            Grid.SetRow(t, row); Grid.SetColumn(t, col);
            grid.Children.Add(t);
        }
        grid.RowDefinitions.Add(new RowDefinition());
        Add(0, 0, "Sensor", "MutedBrush", true); Add(0, 1, "Now", "MutedBrush", true);
        Add(0, 2, "Lowest", "MutedBrush", true); Add(0, 3, "Highest", "MutedBrush", true);
        var n = 1;
        foreach (var r in rows)
        {
            grid.RowDefinitions.Add(new RowDefinition());
            Add(n, 0, r.Name, "TextBrush");
            Add(n, 1, Format(r, r.Value, unit), "TextBrush", true);
            Add(n, 2, Format(r, r.Min, unit), "MutedBrush");
            Add(n, 3, Format(r, r.Max, unit), "MutedBrush");
            n++;
        }
        return grid;
    }
}

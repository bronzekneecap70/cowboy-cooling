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

    public static Border SourceTag(LimitSource s) =>
        Tag(LimitSourceText.Tag(s), s == LimitSource.GeneralEstimate ? Res("InputBrush") : Res("HoverBrush"),
            s == LimitSource.GeneralEstimate ? Res("SandBrush") : Res("AccentBrush"), LimitSourceText.Explain(s));

    public static Border Card(UIElement child, double width = double.NaN) => new()
    {
        Style = (Style)Application.Current.FindResource("Card"),
        Child = child,
        Width = width,
        Margin = new Thickness(0, 0, 12, 12),
        VerticalAlignment = VerticalAlignment.Top,
    };

    public static TextBlock Text(string s, double size = 13, string brush = "TextBrush", bool bold = false) => new()
    {
        Text = s,
        FontSize = size,
        Foreground = Res(brush),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
    };

    public static UIElement Note(string s) => Card(Text(s, 13, "MutedBrush"));

    /// <summary>A 60-second line of the last values (no axis: it only shows the trend).</summary>
    public static UIElement Spark(IReadOnlyList<double> values, Brush stroke)
    {
        var line = new Polyline { Stroke = stroke, StrokeThickness = 2, Height = 34, Width = 220, Stretch = Stretch.None };
        if (values.Count >= 2)
        {
            var min = values.Min() - 2; var max = values.Max() + 2;
            for (var i = 0; i < values.Count; i++)
                line.Points.Add(new Point(i * 220.0 / 59, 32 - (values[i] - min) / (max - min) * 30));
        }
        return line;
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

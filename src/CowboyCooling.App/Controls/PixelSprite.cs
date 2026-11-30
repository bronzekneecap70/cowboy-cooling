using System.Windows;
using System.Windows.Media;
using CowboyCooling.App.Art;

namespace CowboyCooling.App.Controls;

/// <summary>Draws one frame of the cowboy pixel art at a whole-number scale (crisp pixels).</summary>
public sealed class PixelSprite : FrameworkElement
{
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale), typeof(double), typeof(PixelSprite),
        new FrameworkPropertyMetadata(3.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FrameProperty = DependencyProperty.Register(
        nameof(Frame), typeof(string), typeof(PixelSprite),
        new FrameworkPropertyMetadata("deputy_ok", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public double Scale { get => (double)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }
    public string Frame { get => (string)GetValue(FrameProperty); set => SetValue(FrameProperty, value); }

    private static readonly Dictionary<string, Dictionary<char, StreamGeometry>> Cache = new();
    private static readonly Dictionary<char, Brush> Brushes = new();

    public PixelSprite()
    {
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    private string[] Rows => CowboyArt.Frames.TryGetValue(Frame, out var rows) ? rows : CowboyArt.Frames["deputy_ok"];

    protected override Size MeasureOverride(Size available) => new(Rows[0].Length * Scale, Rows.Length * Scale);

    protected override void OnRender(DrawingContext dc)
    {
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        foreach (var (c, geometry) in Layers(Frame))
            dc.DrawGeometry(BrushFor(c), null, geometry);
        dc.Pop();
    }

    private static Brush BrushFor(char c)
    {
        if (Brushes.TryGetValue(c, out var b)) return b;
        var rgb = CowboyArt.Colors[c];
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return Brushes[c] = brush;
    }

    /// <summary>One geometry per color, one rectangle per run of same-colored pixels (built once per frame).</summary>
    private Dictionary<char, StreamGeometry> Layers(string frame)
    {
        if (Cache.TryGetValue(frame, out var cached)) return cached;
        var rows = Rows;
        var contexts = new Dictionary<char, (StreamGeometry G, StreamGeometryContext Ctx)>();
        for (var y = 0; y < rows.Length; y++)
        {
            var row = rows[y];
            var x = 0;
            while (x < row.Length)
            {
                var c = row[x];
                if (c == '.') { x++; continue; }
                var run = 1;
                while (x + run < row.Length && row[x + run] == c) run++;
                if (!contexts.TryGetValue(c, out var entry))
                {
                    var g = new StreamGeometry();
                    entry = (g, g.Open());
                    contexts[c] = entry;
                }
                PixelText.AddRect(entry.Ctx, x, y, run, 1);
                x += run;
            }
        }
        var result = new Dictionary<char, StreamGeometry>();
        foreach (var (c, (g, ctx)) in contexts)
        {
            ctx.Close();
            g.Freeze();
            result[c] = g;
        }
        return Cache[frame] = result;
    }
}

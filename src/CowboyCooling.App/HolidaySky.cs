using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using CowboyCooling.Core;

namespace CowboyCooling.App;

/// <summary>
/// The holiday background behind the pages, to the left of Deputy (owner approved, holiday-preview.png).
/// Only shapes; the same in light and dark colors.
/// </summary>
public static class HolidaySky
{
    private const double W = 520, H = 300;

    private static readonly Color Red = Color.FromRgb(214, 52, 52), White = Color.FromRgb(246, 244, 238), Gold = Color.FromRgb(240, 196, 60),
        Blue = Color.FromRgb(50, 90, 200), Cactus = Color.FromRgb(70, 140, 90), Wood = Color.FromRgb(150, 110, 60);

    public static UIElement? Build(Holiday holiday, DateTime now)
    {
        if (holiday == Holiday.None) return null;
        var c = new Canvas { Width = W, Height = H, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 230, 30) };
        var gy = H;
        switch (holiday)
        {
            case Holiday.Halloween:
                Disc(c, 380, 20, 90, Color.FromRgb(240, 150, 70));
                foreach (var (x, y) in new[] { (330.0, 60.0), (300, 110), (470, 150) })
                    Poly(c, Color.FromRgb(30, 20, 40), (x, y), (x + 12, y + 6), (x + 24, y), (x + 12, y + 12));
                var ring = new Ellipse { Width = 40, Height = 40, Stroke = new SolidColorBrush(Wood), StrokeThickness = 4 };
                Put(c, ring, 200, gy - 40);
                break;
            case Holiday.Christmas:
                for (var i = 0; i < 40; i++) Box(c, (i * 97) % W, (i * 53) % (H - 30), 3, 3, White);
                Box(c, 0, gy - 8, W, 8, White);
                Box(c, 280, gy - 90, 18, 90, Cactus); Box(c, 258, gy - 60, 22, 10, Cactus); Box(c, 258, gy - 80, 10, 30, Cactus);
                for (var i = 0; i < 6; i++) Box(c, 286, gy - 85 + i * 14, 5, 5, new[] { Red, Gold, Blue }[i % 3]);
                Star(c, 420, 66, 28, Color.FromRgb(240, 220, 150));
                break;
            case Holiday.NewYear:
                Burst(c, 330, 70, 44, Color.FromRgb(240, 90, 140));
                Burst(c, 450, 120, 44, Color.FromRgb(250, 210, 70));
                Burst(c, 230, 150, 44, Color.FromRgb(90, 200, 230));
                var year = now.Month == 12 ? now.Year + 1 : now.Year;
                var text = new TextBlock { Text = year.ToString(), FontSize = 48, Foreground = new SolidColorBrush(Color.FromRgb(250, 210, 70)) };
                text.SetResourceReference(TextBlock.FontFamilyProperty, "TitleFont");
                Put(c, text, 20, 190);
                break;
            case Holiday.Valentine:
                var hearts = new[] { (300.0, 60.0), (360, 130), (460, 90), (420, 200), (250, 180), (490, 250) };
                for (var i = 0; i < hearts.Length; i++)
                    Heart(c, hearts[i].Item1, hearts[i].Item2, 12 + (i % 3) * 4, i % 2 == 1 ? Color.FromRgb(240, 120, 160) : Color.FromRgb(230, 70, 110));
                break;
            case Holiday.StPatrick:
                var bands = new[] { Color.FromRgb(228, 60, 60), Color.FromRgb(240, 140, 50), Color.FromRgb(240, 210, 70), Color.FromRgb(80, 170, 90), Color.FromRgb(60, 120, 210), Color.FromRgb(130, 90, 190) };
                for (var i = 0; i < bands.Length; i++)
                {
                    var r = 140 - i * 10;
                    var arc = new Ellipse { Width = r * 2, Height = r * 2, Stroke = new SolidColorBrush(bands[i]), StrokeThickness = 10, Clip = new RectangleGeometry(new Rect(0, 0, r * 2, r)) };
                    Put(c, arc, 190 - r, gy - r);
                }
                Disc(c, 290, gy - 30, 60, Color.FromRgb(40, 34, 40), 36);
                Disc(c, 294, gy - 40, 52, Gold, 24);
                foreach (var x in new[] { 80.0, 160 }) Disc(c, x, gy - 14, 12, Color.FromRgb(90, 190, 100));
                break;
            case Holiday.Easter:
                var eggs = new[] { (40.0, Color.FromRgb(244, 180, 200)), (170, Color.FromRgb(180, 220, 245)), (250, Color.FromRgb(250, 230, 140)), (470, Color.FromRgb(190, 235, 190)) };
                foreach (var (x, col) in eggs) Disc(c, x, gy - 26, 18, col, 24);
                Box(c, 300, gy - 80, 16, 80, Cactus); Box(c, 284, gy - 56, 16, 10, Cactus);
                break;
            case Holiday.July4:
                Burst(c, 330, 70, 44, Color.FromRgb(230, 60, 60));
                Burst(c, 450, 120, 44, Color.FromRgb(240, 240, 250));
                Burst(c, 250, 160, 44, Color.FromRgb(70, 110, 230));
                Box(c, 250, gy - 100, 6, 100, Wood);
                for (var i = 0; i < 7; i++) Box(c, 257, gy - 100 + i * 5, 53, 5, i % 2 == 0 ? Red : White);
                Box(c, 257, gy - 100, 23, 18, Blue);
                Box(c, 200, gy - 30, 120, 6, Wood); Box(c, 200, gy - 30, 6, 30, Wood);
                break;
            case Holiday.Thanksgiving:
                for (var i = 0; i < 18; i++)
                {
                    double x = (i * 131) % (W - 20), y = (i * 71) % (H - 40);
                    Poly(c, new[] { Color.FromRgb(230, 120, 40), Color.FromRgb(170, 80, 40), Color.FromRgb(220, 170, 50) }[i % 3], (x, y), (x + 10, y + 4), (x + 4, y + 12));
                }
                Box(c, 230, gy - 40, 70, 40, Color.FromRgb(220, 190, 110));
                for (var y = gy - 34; y < gy; y += 8) Box(c, 232, y, 66, 2, Color.FromRgb(180, 150, 80));
                break;
        }
        return c;
    }

    private static void Put(Canvas c, UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); c.Children.Add(e); }
    private static void Box(Canvas c, double x, double y, double w, double h, Color col) => Put(c, new Rectangle { Width = w, Height = h, Fill = new SolidColorBrush(col) }, x, y);
    private static void Disc(Canvas c, double x, double y, double w, Color col, double h = double.NaN) => Put(c, new Ellipse { Width = w, Height = double.IsNaN(h) ? w : h, Fill = new SolidColorBrush(col) }, x, y);

    private static void Poly(Canvas c, Color col, params (double X, double Y)[] pts)
    {
        var p = new Polygon { Fill = new SolidColorBrush(col) };
        foreach (var (x, y) in pts) p.Points.Add(new Point(x, y));
        c.Children.Add(p);
    }

    private static void Burst(Canvas c, double cx, double cy, double r, Color col)
    {
        for (var i = 0; i < 12; i++)
        {
            var a = i * Math.PI / 6;
            c.Children.Add(new Line { X1 = cx + Math.Cos(a) * r * 0.35, Y1 = cy + Math.Sin(a) * r * 0.35, X2 = cx + Math.Cos(a) * r, Y2 = cy + Math.Sin(a) * r, Stroke = new SolidColorBrush(col), StrokeThickness = 3 });
        }
    }

    private static void Star(Canvas c, double cx, double cy, double r, Color col)
    {
        var p = new Polygon { Fill = new SolidColorBrush(col) };
        for (var i = 0; i < 10; i++)
        {
            var a = -Math.PI / 2 + i * Math.PI / 5;
            var rr = i % 2 == 0 ? r : r * 0.45;
            p.Points.Add(new Point(cx + Math.Cos(a) * rr, cy + Math.Sin(a) * rr));
        }
        c.Children.Add(p);
    }

    private static void Heart(Canvas c, double cx, double cy, double s, Color col)
    {
        Disc(c, cx - s, cy - s, s, col);
        Disc(c, cx, cy - s, s, col);
        Poly(c, col, (cx - s, cy - s / 2 + 1), (cx + s, cy - s / 2 + 1), (cx, cy + s));
    }
}

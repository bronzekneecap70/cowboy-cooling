namespace CowboyCooling.Core.Art;

/// <summary>
/// Deputy's Western pixel font, like the letters on an old "Wanted" poster: thick stems with slab serifs.
/// It is made from the 5x7 <see cref="PixelFont"/>: the outer stems get 1 more pixel to the outside, a single
/// center stem (I, T, 1) gets 1 more pixel to the right, and the outer stems get a serif at the top and bottom line.
/// Glyphs are 9x7.
/// </summary>
public static class WesternFont
{
    public const int GlyphWidth = 9;
    public const int GlyphHeight = PixelFont.GlyphHeight;
    public const int Advance = GlyphWidth;          // the glyphs have empty outer columns
    public const int LineAdvance = GlyphHeight + 3;

    private static readonly Dictionary<char, string[]> Cache = new();

    public static string[] Glyph(char c)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(c, out var g)) return g;
            return Cache[c] = Make(PixelFont.Glyph(c));
        }
    }

    public static string[] Make(string[] b)
    {
        var h = b.Length;
        var px = new bool[h, GlyphWidth];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < 5; x++)
                if (b[y][x] == '#') px[y, x + 2] = true;

        // A single center stem: lit in column 2 for 3+ rows, with nothing at its sides (inside the top and bottom line).
        var centerStem = Enumerable.Range(1, h - 2).Where(y => b[y][2] == '#' && Run(b, 2, y) >= 3)
                                   .All(y => b[y][1] != '#' && b[y][3] != '#')
                         && Enumerable.Range(1, h - 2).Any(y => b[y][2] == '#' && Run(b, 2, y) >= 3);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < 5; x++)
            {
                if (b[y][x] != '#' || Run(b, x, y) < 2) continue;
                if (x == 0) px[y, 1] = true;
                else if (x == 4) px[y, 7] = true;
                else if (x == 2 && centerStem && Run(b, x, y) >= 3) px[y, 5] = true;
            }

        // Slab serifs on the outer stems.
        foreach (var (row, next) in new[] { (0, 1), (h - 1, h - 2) })
        {
            if (px[row, 1] && px[next, 1]) px[row, 0] = true;
            if (px[row, 7] && px[next, 7]) px[row, 8] = true;
        }

        var result = new string[h];
        for (var y = 0; y < h; y++)
        {
            var chars = new char[GlyphWidth];
            for (var x = 0; x < GlyphWidth; x++) chars[x] = px[y, x] ? '#' : '.';
            result[y] = new string(chars);
        }
        return result;
    }

    private static int Run(string[] b, int x, int y)
    {
        var n = 1;
        for (var yy = y - 1; yy >= 0 && b[yy][x] == '#'; yy--) n++;
        for (var yy = y + 1; yy < b.Length && b[yy][x] == '#'; yy++) n++;
        return n;
    }
}

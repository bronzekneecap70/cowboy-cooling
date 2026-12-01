namespace CowboyCooling.Core;

/// <summary>Program versions like "1.0.0" or "v1.2". A test version with "-" (for example 1.1.0-beta) is older than the same number without it.</summary>
public static class Versions
{
    public static int Compare(string a, string b)
    {
        var (na, pa) = Split(a);
        var (nb, pb) = Split(b);
        for (var i = 0; i < Math.Max(na.Length, nb.Length); i++)
        {
            var x = i < na.Length ? na[i] : 0;
            var y = i < nb.Length ? nb[i] : 0;
            if (x != y) return x.CompareTo(y);
        }
        if (pa == pb) return 0;
        if (pa is null) return 1;
        if (pb is null) return -1;
        return string.CompareOrdinal(pa, pb);
    }

    public static bool IsNewer(string candidate, string current) => Compare(candidate, current) > 0;

    private static (int[] Numbers, string? Pre) Split(string v)
    {
        v = v.Trim().TrimStart('v', 'V');
        var dash = v.IndexOf('-');
        var pre = dash >= 0 ? v[(dash + 1)..] : null;
        var nums = (dash >= 0 ? v[..dash] : v).Split('.')
            .Select(p => int.TryParse(p, out var n) ? n : 0).ToArray();
        return (nums, pre);
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CowboyCooling.Core.Alerts;

/// <summary>Where the warning lines of a part come from. The user sees this as a tag with a hover explanation.</summary>
public enum LimitSource
{
    /// <summary>Only the general range for this type of part (offline database).</summary>
    GeneralEstimate,
    /// <summary>The part reported its own maximum temperature (for example CPU TjMax).</summary>
    PartReported,
    /// <summary>The exact maximum for this model, from the downloaded parts list.</summary>
    ModelDatabase,
    /// <summary>The user set the lines in Settings.</summary>
    User,
}

public static class LimitSourceText
{
    public static string Tag(LimitSource s) => s switch
    {
        LimitSource.GeneralEstimate => "General estimate",
        LimitSource.PartReported => "Limit from the part",
        LimitSource.ModelDatabase => "Exact limit",
        _ => "Your lines",
    };

    public static string Explain(LimitSource s) => s switch
    {
        LimitSource.GeneralEstimate => "These warning lines are a general range for this type of part. Your part model can have a different safe limit. Go online (button at the top left) to get the exact limit for your part.",
        LimitSource.PartReported => "The part reports its own maximum temperature. The warning lines are set below that limit.",
        LimitSource.ModelDatabase => "The maximum temperature for this exact model comes from the Cowboy Cooling parts list (from the maker's spec page). The warning lines are set below that limit.",
        _ => "You set these warning lines yourself in Settings.",
    };
}

/// <summary>The lines for one part and where they come from.</summary>
public sealed record PartLines(ThresholdSet Lines, LimitSource Source, double? MaxC);

/// <summary>One downloaded parts list (data/temps/parts/&lt;kind&gt;.json).</summary>
public sealed class PartList
{
    [JsonPropertyName("version")] public int Version { get; init; }
    [JsonPropertyName("kind")] public string Kind { get; init; } = "";
    [JsonPropertyName("parts")] public List<PartEntry> Parts { get; init; } = new();

    public static PartList Parse(string json)
    {
        var list = JsonSerializer.Deserialize<PartList>(json) ?? throw new InvalidDataException("Empty parts file.");
        // Refuse a damaged file here, so a bad entry cannot give an error on every sensor tick later.
        if (list.Parts is null || list.Parts.Any(p => p is null || p.Match is null || p.Match.Any(m => m is null)))
            throw new InvalidDataException("Damaged parts file: an entry has no match names.");
        return list;
    }

    /// <summary>The entry for a model name as Windows reports it, or null. The longest match wins.</summary>
    public PartEntry? Find(string modelName)
    {
        var name = Normalize(modelName);
        PartEntry? best = null;
        var bestLength = 0;
        foreach (var part in Parts)
            foreach (var m in part.Match)
            {
                var key = Normalize(m);
                if (key.Length > bestLength && ContainsWord(name, key)) { best = part; bestLength = key.Length; }
            }
        return best;
    }

    /// <summary>Lower case, without maker words and trademark signs, single spaces.</summary>
    public static string Normalize(string s)
    {
        s = s.ToLowerInvariant().Replace("(r)", " ").Replace("(tm)", " ").Replace("®", " ").Replace("™", " ");
        s = Regex.Replace(s, @"\b(amd|intel|nvidia|geforce|radeon|core|processor|cpu|with radeon graphics|\d+-core)\b", " ");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    // "ryzen 7 9800x3d" must not match "ryzen 7 9800x" (and "i9-13900k" must not match "i9-13900ks").
    private static bool ContainsWord(string name, string key)
    {
        var i = name.IndexOf(key, StringComparison.Ordinal);
        while (i >= 0)
        {
            var end = i + key.Length;
            var beforeOk = i == 0 || !char.IsLetterOrDigit(name[i - 1]);
            var afterOk = end == name.Length || !char.IsLetterOrDigit(name[end]);
            if (beforeOk && afterOk) return true;
            i = name.IndexOf(key, i + 1, StringComparison.Ordinal);
        }
        return false;
    }
}

public sealed class PartEntry
{
    [JsonPropertyName("match")] public List<string> Match { get; init; } = new();
    [JsonPropertyName("maxC")] public double MaxC { get; init; }
    [JsonPropertyName("source")] public string Source { get; init; } = "";
}

/// <summary>Chooses the warning lines for a part: user lines, then the model list, then the part's own limit, then the general range.</summary>
public static class PartLimitResolver
{
    public static PartLines Resolve(ThresholdTable general, string kind, string modelName,
        PartList? downloaded, double? partReportedMaxC, ThresholdSet? userLines = null)
    {
        if (userLines is { IsValid: true } user) return new PartLines(user, LimitSource.User, null);

        if (downloaded?.Find(modelName) is { } entry && entry.MaxC > 0)
        {
            var lines = general.For(kind, entry.MaxC);
            if (lines.IsValid) return new PartLines(lines, LimitSource.ModelDatabase, entry.MaxC);
        }

        if (partReportedMaxC is > 0 and < 150 && general.Sensors.TryGetValue(kind, out var e) && e.FromPartLimit is not null)
        {
            var lines = general.For(kind, partReportedMaxC);
            if (lines.IsValid) return new PartLines(lines, LimitSource.PartReported, partReportedMaxC);
        }

        return new PartLines(general.For(kind), LimitSource.GeneralEstimate, null);
    }
}

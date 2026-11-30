using System.Text.Json;
using System.Text.Json.Serialization;

namespace CowboyCooling.Core.Alerts;

/// <summary>The temperature lines (degrees Celsius) where a part goes to Warm, Hot and Danger.</summary>
public sealed record ThresholdSet(
    [property: JsonPropertyName("warm")] double Warm,
    [property: JsonPropertyName("hot")] double Hot,
    [property: JsonPropertyName("danger")] double Danger)
{
    public bool IsValid => Warm < Hot && Hot < Danger;

    /// <summary>The level for a temperature, with no time or hysteresis rules.</summary>
    public AlertLevel LevelFor(double celsius) =>
        celsius >= Danger ? AlertLevel.Danger
        : celsius >= Hot ? AlertLevel.Hot
        : celsius >= Warm ? AlertLevel.Warm
        : AlertLevel.Ok;

    /// <summary>The line that a part must pass to reach this level.</summary>
    public double LineFor(AlertLevel level) => level switch
    {
        AlertLevel.Warm => Warm,
        AlertLevel.Hot => Hot,
        AlertLevel.Danger => Danger,
        _ => double.NegativeInfinity,
    };
}

/// <summary>General starting lines per sensor kind, from data/thresholds.json (updatable data).</summary>
public sealed class ThresholdTable
{
    [JsonPropertyName("version")] public int Version { get; init; }
    [JsonPropertyName("note")] public string Note { get; init; } = "";
    [JsonPropertyName("sensors")] public Dictionary<string, ThresholdEntry> Sensors { get; init; } = new();

    public static ThresholdTable Parse(string json) =>
        JsonSerializer.Deserialize<ThresholdTable>(json) ?? throw new InvalidDataException("Empty threshold file.");

    /// <summary>Lines for a sensor kind. A limit that the part reports itself (for example CPU TjMax) wins.</summary>
    public ThresholdSet For(string kind, double? partLimit = null)
    {
        if (!Sensors.TryGetValue(kind, out var entry))
            throw new KeyNotFoundException($"No warning lines for sensor kind '{kind}'.");
        if (partLimit is { } limit && entry.FromPartLimit is { } rel)
            return new ThresholdSet(limit - rel.Warm, limit - rel.Hot, limit - rel.Danger);
        return entry.Lines;
    }
}

public sealed class ThresholdEntry
{
    [JsonPropertyName("label")] public string Label { get; init; } = "";
    [JsonPropertyName("lines")] public ThresholdSet Lines { get; init; } = new(0, 0, 0);

    /// <summary>Optional: degrees UNDER the part's own limit for each line (warm, hot, danger).</summary>
    [JsonPropertyName("fromPartLimit")] public ThresholdSet? FromPartLimit { get; init; }
}

namespace CowboyCooling.Core.History;

/// <summary>One point on a history graph: the highest and the average temperature in a time slot.</summary>
public sealed record HistoryPoint(DateTime Start, double MaxC, double AvgC);

/// <summary>
/// Temperature history per part, kept in memory and saved on this PC only.
/// Slots: 10 seconds (last hour), 10 minutes (today), 1 day (this week and older, up to 30 days).
/// </summary>
public sealed class TempHistory
{
    public static readonly TimeSpan FineSlot = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan DaySlot = TimeSpan.FromMinutes(10);

    public Dictionary<string, List<HistoryPoint>> Fine { get; init; } = new();
    public Dictionary<string, List<HistoryPoint>> Day { get; init; } = new();
    public Dictionary<string, List<HistoryPoint>> Week { get; init; } = new();
    public Dictionary<string, string> Labels { get; init; } = new();

    public void Add(string key, string label, double tempC, DateTime at)
    {
        Labels[key] = label;
        AddTo(Fine, key, tempC, Floor(at, FineSlot), TimeSpan.FromHours(1), at);
        AddTo(Day, key, tempC, Floor(at, DaySlot), TimeSpan.FromHours(24), at);
        AddTo(Week, key, tempC, at.Date, TimeSpan.FromDays(30), at);
    }

    public IReadOnlyList<HistoryPoint> LastHour(string key, DateTime now) => Since(Fine, key, now - TimeSpan.FromHours(1));
    public IReadOnlyList<HistoryPoint> Today(string key, DateTime now) => Since(Day, key, now.Date);
    public IReadOnlyList<HistoryPoint> ThisWeek(string key, DateTime now) => Since(Week, key, now.Date.AddDays(-6));

    private static IReadOnlyList<HistoryPoint> Since(Dictionary<string, List<HistoryPoint>> d, string key, DateTime from) =>
        d.TryGetValue(key, out var list) ? list.Where(p => p.Start >= from).ToList() : Array.Empty<HistoryPoint>();

    private static DateTime Floor(DateTime t, TimeSpan slot) => new(t.Ticks - t.Ticks % slot.Ticks, t.Kind);

    // Each point keeps a running average; Count is stored in the average's weight via the slot's sample count.
    private readonly Dictionary<(Dictionary<string, List<HistoryPoint>>, string, DateTime), int> _counts = new();

    private void AddTo(Dictionary<string, List<HistoryPoint>> d, string key, double t, DateTime slot, TimeSpan keep, DateTime now)
    {
        if (!d.TryGetValue(key, out var list)) d[key] = list = new List<HistoryPoint>();
        var last = list.Count > 0 ? list[^1] : null;
        if (last is not null && last.Start == slot)
        {
            var k = (d, key, slot);
            var n = _counts.TryGetValue(k, out var c) ? c : 1;
            list[^1] = new HistoryPoint(slot, Math.Max(last.MaxC, t), (last.AvgC * n + t) / (n + 1));
            _counts[k] = n + 1;
        }
        else
        {
            if (last is not null) _counts.Remove((d, key, last.Start));
            list.Add(new HistoryPoint(slot, t, t));
            _counts[(d, key, slot)] = 1;
        }
        while (list.Count > 0 && list[0].Start < now - keep) list.RemoveAt(0);
    }
}

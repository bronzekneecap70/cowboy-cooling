using CowboyCooling.Core.Alerts;

namespace CowboyCooling.Core.History;

/// <summary>The highest temperature of one group (CPU, Graphics Card or Storage) on one day.</summary>
public sealed record RoundupGroup(string Name, double MaxC);

/// <summary>
/// The Daily Roundup: one short note per day. The highest temperature of each group, the number of Hot and
/// Danger alerts, and the game time from Rodeo Mode. Made from data on this PC only; never sent.
/// </summary>
public sealed record DailyRoundup(DateTime Date, List<RoundupGroup> Groups, int HotAlerts, int DangerAlerts, TimeSpan GameTime);

/// <summary>Roundups of the last 30 days, the alert counts per day, and the last day Deputy said a roundup.</summary>
public sealed class RoundupBook
{
    public const int KeepDays = 30;
    public static readonly string[] GroupOrder = { "CPU", "Graphics Card", "Storage" };

    public List<DailyRoundup> Days { get; init; } = new();
    /// <summary>Hot and Danger alerts per day ("yyyy-MM-dd" -> [hot, danger]).</summary>
    public Dictionary<string, int[]> Alerts { get; init; } = new();
    public DateTime? LastSaid { get; set; }

    public static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Counts one new Hot or Danger alert on that day.</summary>
    public void CountAlert(DateTime at, AlertLevel level)
    {
        if (level < AlertLevel.Hot) return;
        var key = DayKey(at);
        if (!Alerts.TryGetValue(key, out var c)) Alerts[key] = c = new int[2];
        c[level == AlertLevel.Danger ? 1 : 0]++;
    }

    /// <summary>
    /// The group of a history key ("partId|kind"): CPU (with the graphics in the CPU), Graphics Card (with its
    /// hot spot and memory) or Storage. Null for other parts.
    /// </summary>
    public static string? GroupOf(string key, string label)
    {
        var kind = key[(key.LastIndexOf('|') + 1)..];
        return kind switch
        {
            "cpu" => "CPU",
            "gpu" when label.StartsWith("Graphics in the CPU", StringComparison.OrdinalIgnoreCase) => "CPU",
            "gpu" or "gpuHotSpot" or "gpuMemory" => "Graphics Card",
            "nvme" or "hdd" => "Storage",
            _ => null,
        };
    }

    /// <summary>Makes the roundup of one day from the history, the alert counts and the rodeo sessions. Null when the day has no data.</summary>
    public DailyRoundup? Build(DateTime day, TempHistory history, IEnumerable<RodeoReport> rodeos)
    {
        day = day.Date;
        var groups = new Dictionary<string, double>();
        foreach (var (key, points) in history.Week)
        {
            var label = history.Labels.TryGetValue(key, out var l) ? l : "";
            if (GroupOf(key, label) is not { } g) continue;
            foreach (var p in points.Where(p => p.Start.Date == day))
                groups[g] = groups.TryGetValue(g, out var m) ? Math.Max(m, p.MaxC) : p.MaxC;
        }
        if (groups.Count == 0) return null;

        var games = TimeSpan.Zero;
        foreach (var r in rodeos)
        {
            var from = r.Start > day ? r.Start : day;
            var to = r.End < day.AddDays(1) ? r.End : day.AddDays(1);
            if (to > from) games += to - from;
        }
        var alerts = Alerts.TryGetValue(DayKey(day), out var c) ? c : new int[2];
        return new DailyRoundup(day,
            GroupOrder.Where(groups.ContainsKey).Select(g => new RoundupGroup(g, Math.Round(groups[g], 1))).ToList(),
            alerts[0], alerts[1], games);
    }

    /// <summary>
    /// At the first start of a new day: makes the roundup of the last day before today that has data, keeps it,
    /// and returns it once. Returns null when it was already said today or there is nothing to say.
    /// </summary>
    public DailyRoundup? ForToday(DateTime now, TempHistory history, IEnumerable<RodeoReport> rodeos)
    {
        var today = now.Date;
        if (LastSaid?.Date == today) return null;
        LastSaid = today;
        var last = history.Week.Values.SelectMany(l => l).Select(p => p.Start.Date).Where(d => d < today)
            .DefaultIfEmpty(DateTime.MinValue).Max();
        DailyRoundup? roundup = last == DateTime.MinValue ? null : Build(last, history, rodeos);
        if (roundup is not null)
        {
            Days.RemoveAll(d => d.Date == roundup.Date);
            Days.Insert(0, roundup);
            Days.Sort((a, b) => b.Date.CompareTo(a.Date));
        }
        Days.RemoveAll(d => d.Date < today.AddDays(-KeepDays));
        foreach (var k in Alerts.Keys.Where(k => string.CompareOrdinal(k, DayKey(today.AddDays(-KeepDays))) < 0).ToList()) Alerts.Remove(k);
        return roundup;
    }
}

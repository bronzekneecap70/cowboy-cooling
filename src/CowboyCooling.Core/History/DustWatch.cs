namespace CowboyCooling.Core.History;

/// <summary>The result of a dust check for one part group.</summary>
public sealed record DustRise(string Group, double BeforeC, double NowC)
{
    public double RiseC => NowC - BeforeC;
}

/// <summary>
/// Dust and paste reminder (roadmap part 2). Dust makes a PC run warmer at the same work, slowly, over weeks.
/// So each day keeps the average temperature of the CPU and the Graphics Card only while the part is calm
/// (load under 20 %). The median of the last 7 calm days is compared with the median of 7 calm days at least
/// 3 weeks earlier. A rise of 5 °C or more means "time to clean the dust". A timed reminder every 90 days
/// is optional. Data stays on this PC.
/// </summary>
public sealed class DustWatch
{
    public const double CalmLoad = 20;
    public const double RiseLine = 5;
    public const int MinDays = 4;
    public const int KeepDays = 120;
    public static readonly TimeSpan MinSamplesPerDay = TimeSpan.FromMinutes(10);

    /// <summary>"yyyy-MM-dd" -> group -> [sum of °C, samples].</summary>
    public Dictionary<string, Dictionary<string, double[]>> Days { get; init; } = new();
    /// <summary>The day the user said "I cleaned it" (calm days before it no longer count). Also the start of the timer.</summary>
    public DateTime? Cleaned { get; set; }
    public DateTime? FirstSeen { get; set; }
    public DateTime? SnoozeUntil { get; set; }
    public DateTime? LastSaid { get; set; }
    public bool TimedReminder { get; set; } = true;
    public int ReminderDays { get; set; } = 90;

    /// <summary>Adds one reading. Only calm readings (load known and under 20 %) of CPU and Graphics Card count.</summary>
    public void Add(string group, double tempC, double? loadPercent, DateTime at)
    {
        FirstSeen ??= at.Date;
        if (loadPercent is not { } load || load >= CalmLoad) return;
        if (group is not ("CPU" or "Graphics Card")) return;
        var key = RoundupBook.DayKey(at);
        if (!Days.TryGetValue(key, out var day)) Days[key] = day = new Dictionary<string, double[]>();
        if (!day.TryGetValue(group, out var s)) day[group] = s = new double[2];
        s[0] += tempC; s[1]++;
    }

    /// <summary>Calm averages per day for a group, newest first. A day needs about 10 minutes of calm readings (at 1 s).</summary>
    private List<(DateTime Day, double AvgC)> CalmDays(string group, int minSamples)
    {
        var list = new List<(DateTime, double)>();
        foreach (var (key, day) in Days)
        {
            if (!day.TryGetValue(group, out var s) || s[1] < minSamples) continue;
            var d = DateTime.ParseExact(key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            if (Cleaned is { } c && d < c.Date) continue;
            list.Add((d, s[0] / s[1]));
        }
        return list.OrderByDescending(x => x.Item1).ToList();
    }

    private static double Median(IEnumerable<double> values)
    {
        var v = values.OrderBy(x => x).ToList();
        return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
    }

    /// <summary>The rise for a group, or null when there are not enough calm days yet. minSamples: samples per day (600 at 1 s).</summary>
    public DustRise? Rise(string group, int minSamples = 600)
    {
        var days = CalmDays(group, minSamples);
        var recent = days.Take(7).ToList();
        if (recent.Count < MinDays) return null;
        var newest = recent[0].Day;
        // The "before" days: the oldest calm days, at least 21 days before the newest one.
        var before = days.Where(d => d.Day <= newest.AddDays(-21)).OrderBy(d => d.Day).Take(7).ToList();
        if (before.Count < MinDays) return null;
        return new DustRise(group, Math.Round(Median(before.Select(d => d.AvgC)), 1), Math.Round(Median(recent.Select(d => d.AvgC)), 1));
    }

    /// <summary>True when the history is long enough to compare (for the "still learning" text).</summary>
    public int CalmDayCount(int minSamples = 600) => new[] { "CPU", "Graphics Card" }.Max(g => CalmDays(g, minSamples).Count);

    /// <summary>What Deputy should say now: a rise, the timed reminder, or nothing. At most once in 7 days and never while snoozed.</summary>
    public (IReadOnlyList<DustRise> Rises, bool Timed)? Check(DateTime now, int minSamples = 600)
    {
        if (SnoozeUntil is { } s && now < s) return null;
        if (LastSaid is { } l && now - l < TimeSpan.FromDays(7)) return null;
        var rises = new[] { "CPU", "Graphics Card" }.Select(g => Rise(g, minSamples)).OfType<DustRise>().Where(r => r.RiseC >= RiseLine).ToList();
        var timed = TimedDue(now);
        if (rises.Count == 0 && !timed) return null;
        LastSaid = now;
        return (rises, timed);
    }

    /// <summary>True when the timed reminder is on and 90 days have passed since the first start or the last cleaning.</summary>
    public bool TimedDue(DateTime now) => TimedReminder && (Cleaned ?? FirstSeen) is { } from && now - from >= TimeSpan.FromDays(ReminderDays);

    public void Snooze(DateTime now, int days = 14) => SnoozeUntil = now.AddDays(days);

    /// <summary>"I cleaned it": a new start for the compare and the timer.</summary>
    public void MarkCleaned(DateTime now) { Cleaned = now.Date; SnoozeUntil = null; }

    public void Trim(DateTime now)
    {
        var oldest = RoundupBook.DayKey(now.AddDays(-KeepDays));
        foreach (var k in Days.Keys.Where(k => string.CompareOrdinal(k, oldest) < 0).ToList()) Days.Remove(k);
    }
}

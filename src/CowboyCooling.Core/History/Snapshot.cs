namespace CowboyCooling.Core.History;

/// <summary>One part in a snapshot: average and highest temperature over the snapshot time.</summary>
public sealed record SnapPart(string Label, double AvgC, double MaxC);

/// <summary>One fan in a snapshot: average speed in RPM.</summary>
public sealed record SnapFan(string Label, double Rpm);

/// <summary>A before-and-after snapshot (roadmap part 3): one minute of values at rest, saved on this PC.</summary>
public sealed record Snapshot(string Name, DateTime Taken, List<SnapPart> Parts, List<SnapFan> Fans);

/// <summary>One line of the compare table. Change: after minus before (negative = cooler or slower).</summary>
public sealed record SnapRow(string Label, double? Before, double? After, bool IsFan)
{
    public double? Change => Before is { } b && After is { } a ? a - b : null;
}

/// <summary>Collects values for one snapshot, then makes it. The main window feeds it on each tick.</summary>
public sealed class SnapshotRecorder
{
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(60);
    public const int Keep = 10;

    private readonly Dictionary<string, (double Sum, double Max, int N)> _temps = new();
    private readonly Dictionary<string, (double Sum, int N)> _fans = new();
    private readonly List<string> _order = new();
    private readonly List<string> _fanOrder = new();

    public DateTime Started { get; }
    public SnapshotRecorder(DateTime started) => Started = started;

    public double Progress(DateTime now) => Math.Clamp((now - Started) / Length, 0, 1);
    public bool Done(DateTime now) => now - Started >= Length;

    public void AddTemp(string label, double c)
    {
        if (!_temps.TryGetValue(label, out var s)) { _order.Add(label); s = (0, double.MinValue, 0); }
        _temps[label] = (s.Sum + c, Math.Max(s.Max, c), s.N + 1);
    }

    public void AddFan(string label, double rpm)
    {
        if (!_fans.TryGetValue(label, out var s)) { _fanOrder.Add(label); s = (0, 0); }
        _fans[label] = (s.Sum + rpm, s.N + 1);
    }

    public Snapshot Make(string name) => new(name, Started,
        _order.Select(l => new SnapPart(l, Math.Round(_temps[l].Sum / _temps[l].N, 1), Math.Round(_temps[l].Max, 1))).ToList(),
        _fanOrder.Select(l => new SnapFan(l, Math.Round(_fans[l].Sum / _fans[l].N))).ToList());

    /// <summary>Lines for the compare table: every part and fan that is in one of the two snapshots, in the order of "before".</summary>
    public static List<SnapRow> Compare(Snapshot before, Snapshot after)
    {
        var rows = new List<SnapRow>();
        foreach (var label in before.Parts.Select(p => p.Label).Concat(after.Parts.Select(p => p.Label)).Distinct())
            rows.Add(new SnapRow(label, before.Parts.FirstOrDefault(p => p.Label == label)?.AvgC, after.Parts.FirstOrDefault(p => p.Label == label)?.AvgC, false));
        foreach (var label in before.Fans.Select(f => f.Label).Concat(after.Fans.Select(f => f.Label)).Distinct())
            rows.Add(new SnapRow(label, before.Fans.FirstOrDefault(f => f.Label == label)?.Rpm, after.Fans.FirstOrDefault(f => f.Label == label)?.Rpm, true));
        return rows;
    }
}

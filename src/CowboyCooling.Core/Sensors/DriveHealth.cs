namespace CowboyCooling.Core.Sensors;

/// <summary>The drive's own health verdict (the same one CrystalDiskInfo shows), as the library reports it.</summary>
public enum DriveVerdict { Unknown, Good, Caution, Bad }

/// <summary>What one drive reports about its health. Read only. Life: % of life left (100 = new), when the drive reports it.</summary>
public sealed record DriveHealthInfo(string PartId, string Name, bool IsNvme, bool IsSsd, DriveVerdict Verdict, double? LifeLeft,
    IReadOnlyDictionary<int, ulong> RawAttributes);

/// <summary>The result for the user: one level and the reasons in plain words.</summary>
public sealed record DriveHealthResult(DriveVerdict Level, IReadOnlyList<string> Reasons);

/// <summary>
/// Drive health for SSDs and hard disks (roadmap part 5). Uses the drive's own verdict and three SMART counters
/// that mean real damage on any SATA drive: reallocated sectors (5), sectors waiting for reallocation (197) and
/// sectors that could not be read (198). Read only: Cowboy Cooling never writes to a drive.
/// </summary>
public static class DriveHealthCheck
{
    public static readonly (int Id, string Words)[] DamageCounters =
    {
        (5, "sectors moved to spare space (reallocated)"),
        (197, "sectors waiting to be moved (pending)"),
        (198, "sectors that could not be read (uncorrectable)"),
    };

    public static DriveHealthResult Evaluate(DriveHealthInfo d)
    {
        var reasons = new List<string>();
        var level = d.Verdict;
        if (d.Verdict == DriveVerdict.Bad) reasons.Add("The drive itself reports a bad health state.");
        else if (d.Verdict == DriveVerdict.Caution) reasons.Add("The drive itself reports a caution state.");

        if (!d.IsNvme)
            foreach (var (id, words) in DamageCounters)
                if (d.RawAttributes.TryGetValue(id, out var raw) && raw > 0)
                {
                    reasons.Add($"{raw} {words}.");
                    if (level < DriveVerdict.Caution) level = DriveVerdict.Caution;
                }

        if (d.LifeLeft is { } life && life <= 10)
        {
            reasons.Add($"Only {life:0} % of the drive's write life is left.");
            if (level < DriveVerdict.Caution) level = DriveVerdict.Caution;
        }
        if (level == DriveVerdict.Unknown && (d.LifeLeft is not null || d.RawAttributes.Count > 0)) level = DriveVerdict.Good;
        return new DriveHealthResult(level, reasons);
    }
}

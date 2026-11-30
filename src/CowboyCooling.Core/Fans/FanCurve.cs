using CowboyCooling.Core.Alerts;

namespace CowboyCooling.Core.Fans;

/// <summary>Which temperature a fan follows.</summary>
public enum FanSource { Hottest, Cpu, Gpu }

/// <summary>One point of a fan curve: at this temperature, this fan speed in %.</summary>
public sealed record FanPoint(double TempC, double Percent);

/// <summary>A fan curve: straight lines between the points. Below the first point: first %; above the last: last %.</summary>
public sealed record FanCurve(IReadOnlyList<FanPoint> Points)
{
    public double At(double tempC)
    {
        var p = Points;
        if (p.Count == 0) return 100;
        if (tempC <= p[0].TempC) return p[0].Percent;
        for (var i = 1; i < p.Count; i++)
            if (tempC <= p[i].TempC)
            {
                var a = p[i - 1]; var b = p[i];
                return a.Percent + (b.Percent - a.Percent) * (tempC - a.TempC) / (b.TempC - a.TempC);
            }
        return p[^1].Percent;
    }

    /// <summary>Temperatures go up, speeds never go down as it gets hotter, and every speed is 0 to 100 %.</summary>
    public bool IsValid() =>
        Points.Count >= 2
        && Points.All(x => x.Percent is >= 0 and <= 100)
        && Points.Zip(Points.Skip(1)).All(t => t.Second.TempC > t.First.TempC && t.Second.Percent >= t.First.Percent);
}

/// <summary>Ready-made curves. The program suggests one; the user sees every change and must click Yes.</summary>
public static class FanPresets
{
    public static readonly FanCurve Quiet = new(new[] { new FanPoint(40, 30), new FanPoint(60, 40), new FanPoint(75, 65), new FanPoint(85, 100) });
    public static readonly FanCurve Balanced = new(new[] { new FanPoint(40, 35), new FanPoint(60, 50), new FanPoint(70, 70), new FanPoint(80, 100) });
    public static readonly FanCurve Cool = new(new[] { new FanPoint(35, 45), new FanPoint(55, 65), new FanPoint(65, 85), new FanPoint(75, 100) });

    public static IReadOnlyList<(string Name, FanCurve Curve, string Explain)> All { get; } = new[]
    {
        ("Quiet", Quiet, "Slow and quiet fans. Parts run warmer, but stay under their Hot line."),
        ("Balanced", Balanced, "A middle way between noise and temperature. Good for most PCs."),
        ("Cool", Cool, "Faster fans that keep parts cooler. More noise."),
    };

    /// <summary>
    /// Suggests a preset from how warm the parts are now. Warm or hotter: Cool. Nothing warm: Balanced.
    /// </summary>
    public static (string Name, FanCurve Curve) Suggest(AlertLevel worst) =>
        worst >= AlertLevel.Warm ? ("Cool", Cool) : ("Balanced", Balanced);
}

/// <summary>The safety rules for fan control (owner rule 2026-11-30).</summary>
public static class FanSafety
{
    /// <summary>No fan goes under this speed.</summary>
    public const double MinPercent = 30;

    /// <summary>Pumps (liquid coolers) must keep a higher speed.</summary>
    public const double MinPumpPercent = 70;

    public static bool IsPump(string name) => name.Contains("pump", StringComparison.OrdinalIgnoreCase);

    /// <summary>The speed to set: full speed when any part is Hot or in Danger; never under the minimum.</summary>
    public static double Target(FanCurve curve, double sourceTempC, AlertLevel worst, string fanName)
    {
        if (worst >= AlertLevel.Hot) return 100;
        var min = IsPump(fanName) ? MinPumpPercent : MinPercent;
        return Math.Clamp(curve.At(sourceTempC), min, 100);
    }

    /// <summary>Only send a new speed when it changed enough (fewer writes, no fan "hunting").</summary>
    public static bool ShouldWrite(double? lastWritten, double target) => lastWritten is null || Math.Abs(lastWritten.Value - target) >= 2;
}

/// <summary>Fan programs from PC makers that can fight with Cowboy Cooling for the fans (process names, lower case).</summary>
public static class FanConflicts
{
    public static readonly IReadOnlyDictionary<string, string> Known = new Dictionary<string, string>
    {
        ["armourycrate.service"] = "Armoury Crate",
        ["armourycrate.usersessionhelper"] = "Armoury Crate",
        ["icue"] = "Corsair iCUE",
        ["msi.centralserver"] = "MSI Center",
        ["msi center"] = "MSI Center",
        ["nzxt cam"] = "NZXT CAM",
        ["fancontrol"] = "Fan Control",
        ["argus"] = "Argus Monitor",
        ["speedfan"] = "SpeedFan",
        ["gigabytecontrolcenter"] = "Gigabyte Control Center",
        ["afterburner"] = "MSI Afterburner",
        ["msiafterburner"] = "MSI Afterburner",
        ["lghub"] = "Logitech G HUB",
    };

    /// <summary>Names of known fan programs among the running process names.</summary>
    public static IReadOnlyList<string> Find(IEnumerable<string> processNames) =>
        processNames.Select(p => p.ToLowerInvariant()).Where(Known.ContainsKey).Select(p => Known[p]).Distinct().ToList();
}

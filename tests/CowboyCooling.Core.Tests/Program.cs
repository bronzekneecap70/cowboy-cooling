using System.Reflection;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.Art;

var tests = typeof(Tests).GetMethods(BindingFlags.Public | BindingFlags.Static);
var failed = 0;
foreach (var t in tests)
{
    try { t.Invoke(null, null); Console.WriteLine($"PASS {t.Name}"); }
    catch (TargetInvocationException e) { failed++; Console.WriteLine($"FAIL {t.Name}: {e.InnerException?.Message}"); }
}
Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
return failed == 0 ? 0 : 1;

static class Tests
{
    static readonly ThresholdSet Gpu = new(75, 83, 90);
    static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

    static ThresholdTable Table() => ThresholdTable.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "thresholds.json")));

    public static void RawLevels()
    {
        Check(Gpu.LevelFor(60) == AlertLevel.Ok, "60 is OK");
        Check(Gpu.LevelFor(75) == AlertLevel.Warm, "75 is Warm");
        Check(Gpu.LevelFor(85) == AlertLevel.Hot, "85 is Hot");
        Check(Gpu.LevelFor(95) == AlertLevel.Danger, "95 is Danger");
    }

    public static void ShortSpikeGivesNoAlert()
    {
        var t = new AlertTracker(Gpu);
        t.Add(95, T0);
        t.Add(95, T0.AddSeconds(5));
        Check(t.Add(60, T0.AddSeconds(6)) == AlertLevel.Ok, "a 6 second spike must not alert");
    }

    public static void RisesAfterTenSeconds()
    {
        var t = new AlertTracker(Gpu);
        t.Add(86, T0);
        Check(t.Add(86, T0.AddSeconds(9)) == AlertLevel.Ok, "not yet at 9 s");
        Check(t.Add(86, T0.AddSeconds(10)) == AlertLevel.Hot, "Hot at 10 s");
    }

    public static void MixedHighReadingsUseLowestLevelSeen()
    {
        var t = new AlertTracker(Gpu);
        t.Add(95, T0);
        t.Add(80, T0.AddSeconds(4));   // drops to Warm range, still above OK
        Check(t.Add(95, T0.AddSeconds(10)) == AlertLevel.Warm, "only Warm held for 10 s");
    }

    public static void FallsOnlyWithMargin()
    {
        var t = new AlertTracker(Gpu);
        t.Add(86, T0); t.Add(86, T0.AddSeconds(10));
        Check(t.Level == AlertLevel.Hot, "start Hot");
        Check(t.Add(82, T0.AddSeconds(11)) == AlertLevel.Hot, "82 is under 83 but inside the 3 degree margin");
        Check(t.Add(79, T0.AddSeconds(12)) == AlertLevel.Warm, "79 is 4 under the Hot line");
        Check(t.Add(60, T0.AddSeconds(13)) == AlertLevel.Ok, "60 is far under Warm");
    }

    public static void BadLinesRefused()
    {
        try { _ = new AlertTracker(new ThresholdSet(90, 80, 70)); }
        catch (ArgumentException) { return; }
        throw new Exception("lines that go down must be refused");
    }

    public static void ThresholdFileIsValid()
    {
        var table = Table();
        Check(table.Version >= 1, "version");
        foreach (var kind in new[] { "cpu", "gpu", "gpuHotSpot", "gpuMemory", "nvme", "hdd", "board" })
        {
            var lines = table.For(kind);
            Check(lines.IsValid, $"{kind} lines must go up");
            Check(table.Sensors[kind].Label.Length > 0, $"{kind} label");
        }
    }

    public static void PartLimitWins()
    {
        var lines = Table().For("cpu", partLimit: 100);
        Check(lines == new ThresholdSet(75, 85, 95), $"TjMax 100 gives 75/85/95, got {lines}");
        var amd = Table().For("cpu", partLimit: 95);
        Check(amd.Danger == 90, "TjMax 95 gives Danger 90");
    }

    public static void TemperatureFormat()
    {
        Check(Temperature.Format(72.4, TempUnit.Celsius) == "72 °C", "C");
        Check(Temperature.Format(100, TempUnit.Fahrenheit) == "212 °F", "F");
    }

    public static void DeputyAlwaysThirdPerson()
    {
        var words = new[] { " I ", " I'M ", " ME ", " MY ", " MINE " };
        var all = DeputyQuotes.Idle.Concat(new[] { "Dashboard", "My parts", "All sensors", "Alerts", "History", "Drive health", "Settings" }.Select(DeputyQuotes.ForTab));
        foreach (var q in all)
        {
            var up = " " + q.ToUpperInvariant().Replace(",", " ").Replace(".", " ").Replace("?", " ") + " ";
            foreach (var w in words) Check(!up.Contains(w), $"first person in: {q}");
        }
        Check(DeputyQuotes.Idle.Count >= 20, "at least 20 idle sayings");
        Check(DeputyQuotes.Idle.Distinct().Count() == DeputyQuotes.Idle.Count, "no double sayings");
    }

    public static void EverySayingFitsThePixelFont()
    {
        var known = new HashSet<char>(PixelFont.Characters);
        foreach (var q in DeputyQuotes.Idle)
            foreach (var c in PixelFont.Normalize(q))
                Check(c == ' ' || known.Contains(c), $"no pixel glyph for '{c}' in: {q}");
    }

    public static void NextIdleNeverRepeats()
    {
        var r = new Random(1);
        string? last = null;
        for (var i = 0; i < 200; i++)
        {
            var next = DeputyQuotes.NextIdle(r, last);
            Check(next != last, "same saying twice");
            last = next;
        }
    }
}

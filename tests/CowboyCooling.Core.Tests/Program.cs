using CowboyCooling.Core.Sensors;
using System.Reflection;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.Art;

var tests = typeof(Tests).GetMethods(BindingFlags.Public | BindingFlags.Static)
    .Concat(typeof(PartTests).GetMethods(BindingFlags.Public | BindingFlags.Static))
    .Concat(typeof(FontTests).GetMethods(BindingFlags.Public | BindingFlags.Static))
    .Concat(typeof(HistoryTests).GetMethods(BindingFlags.Public | BindingFlags.Static))
    .Concat(typeof(HolidayTests).GetMethods(BindingFlags.Public | BindingFlags.Static))
    .Concat(typeof(CheckupTests).GetMethods(BindingFlags.Public | BindingFlags.Static))
    .Concat(typeof(FanTests).GetMethods(BindingFlags.Public | BindingFlags.Static))
    .Concat(typeof(StressTests).GetMethods(BindingFlags.Public | BindingFlags.Static)).ToArray();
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

    static ThresholdTable Table() => ThresholdTable.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "temps", "general.json")));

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
        Check(Temperature.Format(72.4, TempUnit.Celsius) == "72\u00A0°\u2060C", "C");
        Check(Temperature.Format(100, TempUnit.Fahrenheit) == "212\u00A0°\u2060F", "F");
    }

    public static void DeputySpeaksInFirstPerson()
    {
        var all = DeputyQuotes.Idle.Concat(new[] { "Dashboard", "My parts", "All sensors", "Alerts", "History", "Drive health", "Settings" }.Select(DeputyQuotes.ForTab));
        foreach (var q in all)
            Check(!q.ToUpperInvariant().Contains("DEPUTY"), $"Deputy must not talk about himself as Deputy: {q}");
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

    public static void MissingReadingKeepsTheLevelForAShortTime()
    {
        var t = new AlertTracker(Gpu);
        t.Add(95, T0); t.Add(95, T0.AddSeconds(10));
        Check(t.Level == AlertLevel.Danger, "Danger after 10 s");
        Check(t.LevelWithoutReading(T0.AddSeconds(11)) == AlertLevel.Danger, "one missing reading keeps Danger");
        Check(t.LevelWithoutReading(T0.AddSeconds(30)) == AlertLevel.Ok, "a long gap counts as OK");
        Check(new AlertTracker(Gpu).LevelWithoutReading(T0) == AlertLevel.Ok, "no reading ever: OK");
    }
}

static class PartTests
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
    static string Data(string p) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", p));
    static ThresholdTable General() => ThresholdTable.Parse(Data("temps/general.json"));

    public static void DamagedPartListIsRefused()
    {
        var refused = false;
        try { PartList.Parse("{\"kind\":\"cpu\",\"parts\":[{\"match\":null}]}"); }
        catch (InvalidDataException) { refused = true; }
        Check(refused, "a parts entry without match names must be refused");
    }

    public static void ModelMatchIsExact()
    {
        var cpu = PartList.Parse(Data("temps/parts/cpu.json"));
        Check(cpu.Find("AMD Ryzen 7 9800X3D 8-Core Processor")?.MaxC == 95, "9800X3D is 95");
        Check(cpu.Find("AMD Ryzen 7 5800X 8-Core Processor")?.MaxC == 90, "5800X is 90");
        Check(cpu.Find("AMD Ryzen 7 5800X3D 8-Core Processor")?.MaxC == 90, "5800X3D is 90");
        Check(cpu.Find("13th Gen Intel(R) Core(TM) i9-13900K")?.MaxC == 100, "13900K is 100");
        Check(cpu.Find("13th Gen Intel(R) Core(TM) i9-13900KS") is null, "13900KS is not in the list");
        Check(cpu.Find("Some Unknown CPU") is null, "unknown CPU");
    }

    public static void GpuMatchPicksTheLongestName()
    {
        var gpu = PartList.Parse(Data("temps/parts/gpu.json"));
        Check(gpu.Find("NVIDIA GeForce RTX 3090 Ti")?.MaxC == 92, "3090 Ti is 92");
        Check(gpu.Find("NVIDIA GeForce RTX 3090")?.MaxC == 93, "3090 is 93");
        Check(gpu.Find("NVIDIA GeForce RTX 5070 Ti")?.MaxC == 88, "5070 Ti is 88");
        Check(gpu.Find("NVIDIA GeForce RTX 5070")?.MaxC == 85, "5070 is 85");
        Check(gpu.Find("NVIDIA GeForce RTX 2070 SUPER")?.MaxC == 88, "2070 Super is 88");
        Check(gpu.Find("AMD Radeon RX 7900 XTX") is null, "AMD has no published value");
    }

    public static void EveryPartsFileIsValid()
    {
        var manifest = System.Text.Json.JsonDocument.Parse(Data("manifest.json")).RootElement;
        foreach (var f in manifest.GetProperty("files").EnumerateArray())
        {
            var list = PartList.Parse(Data(f.GetString()!));
            Check(General().Sensors.ContainsKey(list.Kind), $"{f}: kind {list.Kind} has general lines");
            foreach (var p in list.Parts)
            {
                Check(p.Match.Count > 0 && p.MaxC is > 50 and < 130, $"{f}: bad entry");
                Check(p.Source.Length > 0, $"{f}: every value needs a source");
                Check(General().For(list.Kind, p.MaxC).IsValid, $"{f}: lines from {p.MaxC} go up");
            }
        }
    }

    public static void ResolverOrder()
    {
        var g = General();
        var cpu = PartList.Parse(Data("temps/parts/cpu.json"));
        var offline = PartLimitResolver.Resolve(g, "cpu", "AMD Ryzen 7 9800X3D", null, null);
        Check(offline.Source == LimitSource.GeneralEstimate, "offline = general estimate");
        var reported = PartLimitResolver.Resolve(g, "cpu", "Unknown CPU", cpu, 105);
        Check(reported.Source == LimitSource.PartReported && reported.Lines.Danger == 100, "part limit");
        var model = PartLimitResolver.Resolve(g, "cpu", "AMD Ryzen 7 9800X3D", cpu, 105);
        Check(model.Source == LimitSource.ModelDatabase && model.Lines.Danger == 90, "model list wins over part report");
        var user = PartLimitResolver.Resolve(g, "cpu", "AMD Ryzen 7 9800X3D", cpu, null, new ThresholdSet(60, 70, 80));
        Check(user.Source == LimitSource.User, "user lines win");
        var hdd = PartLimitResolver.Resolve(g, "hdd", "Disk", null, 70);
        Check(hdd.Source == LimitSource.GeneralEstimate, "hdd has no part-limit rule");
    }

    public static void MainPartsPicksTheRightSensor()
    {
        var r = new List<CowboyCooling.Core.Sensors.SensorReading>
        {
            new("cpu0", CowboyCooling.Core.Sensors.PartType.Cpu, "Some CPU", "t1", CowboyCooling.Core.Sensors.ValueType.Temperature, "Core (Tctl/Tdie)", 61, 40, 70),
            new("cpu0", CowboyCooling.Core.Sensors.PartType.Cpu, "Some CPU", "t2", CowboyCooling.Core.Sensors.ValueType.Temperature, "CCD1 (Tdie)", 58, 40, 70),
            new("cpu0", CowboyCooling.Core.Sensors.PartType.Cpu, "Some CPU", "l1", CowboyCooling.Core.Sensors.ValueType.Load, "CPU Total", 12, 1, 90),
            new("gpu0", CowboyCooling.Core.Sensors.PartType.Gpu, "Graphics card", "g1", CowboyCooling.Core.Sensors.ValueType.Temperature, "GPU Hot Spot", 70, 30, 80),
            new("gpu0", CowboyCooling.Core.Sensors.PartType.Gpu, "Graphics card", "g2", CowboyCooling.Core.Sensors.ValueType.Temperature, "GPU Core", 55, 30, 70),
            new("nvme0", CowboyCooling.Core.Sensors.PartType.Storage, "Some NVMe drive", "s1", CowboyCooling.Core.Sensors.ValueType.Temperature, "Composite Temperature", 41, 35, 50),
        };
        var main = CowboyCooling.Core.Sensors.MainParts.Pick(r);
        Check(main.Count == 3, "3 main parts");
        Check(main[0].TempC == 61 && main[0].LoadPercent == 12 && main[0].Kind == "cpu", "cpu Tctl/Tdie + load");
        Check(main[1].TempC == 55, "GPU Core, not hot spot");
        Check(main[2].Kind == "nvme" && main[2].TempC == 41, "nvme composite");
        Check(CowboyCooling.Core.Sensors.MainParts.GpuExtras(r).Single().Kind == "gpuHotSpot", "hot spot extra");
    }

    public static void IntelDistanceToTjMaxIsNotTheLimit()
    {
        static CowboyCooling.Core.Sensors.SensorReading T(string id, string name, double v) =>
            new("cpu0", CowboyCooling.Core.Sensors.PartType.Cpu, "Some CPU", id, CowboyCooling.Core.Sensors.ValueType.Temperature, name, v, v, v);
        var r = new List<CowboyCooling.Core.Sensors.SensorReading>
        {
            T("t1", "CPU Package", 80), T("t2", "CPU Core #1", 78), T("t3", "CPU Core #1 Distance to TjMax", 22), T("t4", "Core Max", 80),
        };
        var cpu = CowboyCooling.Core.Sensors.MainParts.Pick(r)[0];
        Check(cpu.ReportedMaxC == 100, "TjMax = core + distance (100), not the distance (22)");
        r = new() { T("t1", "CPU Package", 80), T("t3", "CPU Core #1 Distance to TjMax", 22) };
        Check(CowboyCooling.Core.Sensors.MainParts.Pick(r)[0].ReportedMaxC is null, "no core temperature: no limit from the part");
    }

    public static void ZeroDegreesIsNoReading()
    {
        var r = new List<CowboyCooling.Core.Sensors.SensorReading>
        {
            new("cpu0", CowboyCooling.Core.Sensors.PartType.Cpu, "Some CPU", "t1", CowboyCooling.Core.Sensors.ValueType.Temperature, "Core (Tctl/Tdie)", 0, 0, 0),
        };
        Check(CowboyCooling.Core.Sensors.MainParts.Pick(r)[0].TempC is null, "0 C without admin is not a reading");
    }

    public static void BuiltInGraphicsNames()
    {
        Func<string, bool> b = CowboyCooling.Core.Sensors.MainParts.IsBuiltInGraphics;
        Check(b("AMD Radeon(TM) Graphics"), "AMD iGPU");
        Check(b("AMD Radeon 780M"), "780M");
        Check(b("Intel(R) UHD Graphics 770"), "UHD");
        Check(b("Intel(R) Iris(R) Xe Graphics"), "Iris");
        Check(!b("NVIDIA GeForce RTX 4070"), "NVIDIA card");
        Check(!b("AMD Radeon RX 7900 XTX"), "AMD card");
        Check(!b("Intel(R) Arc(TM) A770 Graphics"), "Arc card");
    }
}

static class FontTests
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

    public static void WesternGlyphsHaveTheRightSize()
    {
        foreach (var c in CowboyCooling.Core.Art.PixelFont.Characters)
        {
            var g = CowboyCooling.Core.Art.WesternFont.Glyph(c);
            Check(g.Length == CowboyCooling.Core.Art.WesternFont.GlyphHeight && g.All(r => r.Length == CowboyCooling.Core.Art.WesternFont.GlyphWidth), $"glyph size for '{c}'");
        }
        Check(CowboyCooling.Core.Art.WesternFont.Glyph('T')[3].Count(ch => ch == '#') == 2, "T has a thick center stem");
        Check(CowboyCooling.Core.Art.WesternFont.Glyph('H')[0][0] == '#' && CowboyCooling.Core.Art.WesternFont.Glyph('H')[0][8] == '#', "H has slab serifs");
    }

    public static void PrintPreview()
    {
        // Writes the glyphs as text for a look in the test output (not checked).
        var line = "WANTED";
        for (var y = 0; y < 7; y++)
            Console.WriteLine("  " + string.Concat(line.Select(c => CowboyCooling.Core.Art.WesternFont.Glyph(c)[y].Replace('.', ' '))));
    }
}

static class HistoryTests
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
    static readonly DateTime T0 = new(2026, 1, 5, 12, 0, 0);

    public static void RodeoSkipsToolsAndSleep()
    {
        Check(!CowboyCooling.Core.History.RodeoTracker.IsGame(@"D:\SteamLibrary\steamapps\common\Lossless Scaling\LosslessScaling.exe"), "Lossless Scaling is a tool");
        Check(!CowboyCooling.Core.History.RodeoTracker.IsGame(@"D:\SteamLibrary\steamapps\common\SteamVR\bin\win64\vrmonitor.exe"), "SteamVR is a tool");
        var r = new CowboyCooling.Core.History.RodeoTracker();
        r.Begin("game", T0, @"D:\g\game.exe");
        r.Add("CPU", 90, true, T0.AddHours(5), 5 * 3600); // a gap of 5 hours (sleep)
        var report = r.End(T0.AddMinutes(2));
        Check(report is not null && report.Parts[0].HotSeconds <= 10, "a sleep gap must count at most 10 s");
    }

    public static void HistoryKeepsMaxAndAverage()
    {
        var h = new CowboyCooling.Core.History.TempHistory();
        h.Add("cpu", "CPU", 50, T0);
        h.Add("cpu", "CPU", 70, T0.AddSeconds(3));
        h.Add("cpu", "CPU", 60, T0.AddSeconds(12));
        var hour = h.LastHour("cpu", T0.AddSeconds(20));
        Check(hour.Count == 2, "two 10-second slots");
        Check(hour[0].MaxC == 70 && hour[0].AvgC == 60, $"slot 1 max 70 avg 60, got {hour[0]}");
        Check(h.Today("cpu", T0.AddSeconds(20)).Single().MaxC == 70, "today max");
        h.Add("cpu", "CPU", 40, T0.AddHours(2));
        Check(h.LastHour("cpu", T0.AddHours(2)).Count == 1, "old fine slots are dropped");
        Check(h.ThisWeek("cpu", T0.AddHours(2)).Single().MaxC == 70, "week keeps the day max");
    }

    public static void RoundupOfYesterday()
    {
        var h = new CowboyCooling.Core.History.TempHistory();
        var y = T0.AddDays(-1);
        h.Add("cpu0|cpu", "CPU", 71, y);
        h.Add("igpu|gpu", "Graphics in the CPU", 75, y.AddMinutes(5));
        h.Add("gpu0|gpu", "Graphics Card", 64, y);
        h.Add("gpu0/t/2|gpuHotSpot", "Graphics Card hot spot", 80, y);
        h.Add("/nvme/0|nvme", "C: drive", 45, y);
        h.Add("cpu0|cpu", "CPU", 90, T0); // today: not in yesterday's roundup
        var book = new CowboyCooling.Core.History.RoundupBook();
        book.CountAlert(y, CowboyCooling.Core.Alerts.AlertLevel.Hot);
        book.CountAlert(y, CowboyCooling.Core.Alerts.AlertLevel.Danger);
        book.CountAlert(y, CowboyCooling.Core.Alerts.AlertLevel.Warm);
        var rodeos = new[] { new CowboyCooling.Core.History.RodeoReport("game", y.Date.AddHours(23), y.Date.AddHours(25), new()) };
        var r = book.ForToday(T0, h, rodeos);
        Check(r is not null && r.Date == y.Date, "roundup for yesterday");
        Check(string.Join(",", r!.Groups.Select(g => $"{g.Name}={g.MaxC}")) == "CPU=75,Graphics Card=80,Storage=45", "groups: " + string.Join(",", r.Groups));
        Check(r.HotAlerts == 1 && r.DangerAlerts == 1, "alerts");
        Check(r.GameTime == TimeSpan.FromHours(1), "only the game time inside the day: " + r.GameTime);
        Check(book.ForToday(T0.AddHours(3), h, rodeos) is null, "said once per day");
        Check(book.Days.Count == 1, "kept");
    }

    public static void RoundupSkipsEmptyDays()
    {
        var h = new CowboyCooling.Core.History.TempHistory();
        h.Add("cpu0|cpu", "CPU", 60, T0.AddDays(-3));
        var book = new CowboyCooling.Core.History.RoundupBook();
        var r = book.ForToday(T0, h, Array.Empty<CowboyCooling.Core.History.RodeoReport>());
        Check(r is not null && r.Date == T0.AddDays(-3).Date, "last day with data");
        Check(new CowboyCooling.Core.History.RoundupBook().ForToday(T0, new CowboyCooling.Core.History.TempHistory(), Array.Empty<CowboyCooling.Core.History.RodeoReport>()) is null, "no data, no roundup");
    }

    public static void DustRiseFound()
    {
        var w = new CowboyCooling.Core.History.DustWatch();
        var start = T0.AddDays(-40);
        for (var d = 0; d < 40; d++)
        {
            var temp = d < 10 ? 40 : d >= 33 ? 47 : 43;
            for (var i = 0; i < 3; i++) w.Add("CPU", temp, 5, start.AddDays(d).AddMinutes(i));
            w.Add("CPU", 90, 95, start.AddDays(d)); // busy: not counted
        }
        var r = w.Rise("CPU", minSamples: 3);
        Check(r is not null && r.BeforeC == 40 && r.NowC == 47, "rise 40 -> 47: " + r);
        var said = w.Check(T0, minSamples: 3);
        Check(said is { } x && x.Rises.Count == 1 && !x.Timed, "Deputy speaks");
        Check(w.Check(T0.AddDays(1), minSamples: 3) is null, "not again within 7 days");
        w.MarkCleaned(T0);
        Check(w.Rise("CPU", minSamples: 3) is null, "after cleaning the compare starts again");
    }

    public static void DustTimedReminder()
    {
        var w = new CowboyCooling.Core.History.DustWatch();
        w.Add("CPU", 40, 5, T0);
        Check(w.Check(T0.AddDays(10)) is null, "too early");
        Check(w.Check(T0.AddDays(91)) is { Timed: true }, "after 90 days");
        w.Snooze(T0.AddDays(100));
        Check(w.Check(T0.AddDays(105)) is null, "snoozed");
        w.TimedReminder = false;
        Check(w.Check(T0.AddDays(200)) is null, "timer off");
    }

    public static void SnapshotCompare()
    {
        var r = new CowboyCooling.Core.History.SnapshotRecorder(T0);
        r.AddTemp("CPU", 50); r.AddTemp("CPU", 54); r.AddFan("CPU fan", 900);
        Check(!r.Done(T0.AddSeconds(30)) && r.Done(T0.AddSeconds(60)), "60 seconds");
        var before = r.Make("Before");
        Check(before.Parts.Single().AvgC == 52 && before.Parts.Single().MaxC == 54, "average and highest");
        var r2 = new CowboyCooling.Core.History.SnapshotRecorder(T0.AddDays(1));
        r2.AddTemp("CPU", 45); r2.AddTemp("C: drive", 40); r2.AddFan("CPU fan", 800);
        var rows = CowboyCooling.Core.History.SnapshotRecorder.Compare(before, r2.Make("After"));
        Check(rows.Count == 3 && rows[0].Change == -7 && rows[1].Before is null && rows[2].IsFan && rows[2].Change == -100, "compare rows");
    }

    public static void MoreCpuLimits()
    {
        var list = CowboyCooling.Core.Alerts.PartList.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "temps", "parts", "cpu.json")));
        Check(list.Find("Intel(R) Core(TM) Ultra 9 285K")?.MaxC == 105, "Core Ultra 9 285K");
        Check(list.Find("AMD Ryzen 5 7600X3D 6-Core Processor")?.MaxC == 89, "7600X3D is not the 7600");
        Check(list.Find("AMD Ryzen 5 7600 6-Core Processor")?.MaxC == 95, "7600");
        Check(list.Find("AMD Ryzen 7 9700X 8-Core Processor")?.MaxC == 95, "9700X");
    }

    public static void DriveHealthRules()
    {
        DriveHealthInfo D(DriveVerdict v, double? life, params (int, ulong)[] raws) =>
            new("/hdd/1", "x", false, false, v, life, raws.ToDictionary(r => r.Item1, r => r.Item2));
        Check(DriveHealthCheck.Evaluate(D(DriveVerdict.Good, 98, (5, 0))).Level == DriveVerdict.Good, "good");
        var pending = DriveHealthCheck.Evaluate(D(DriveVerdict.Good, null, (197, 8)));
        Check(pending.Level == DriveVerdict.Caution && pending.Reasons.Single().StartsWith("8 sectors waiting"), "pending sectors give Caution");
        Check(DriveHealthCheck.Evaluate(D(DriveVerdict.Bad, null)).Level == DriveVerdict.Bad, "drive's own Bad");
        Check(DriveHealthCheck.Evaluate(D(DriveVerdict.Unknown, 7)).Level == DriveVerdict.Caution, "low life");
        Check(DriveHealthCheck.Evaluate(D(DriveVerdict.Unknown, null)).Level == DriveVerdict.Unknown, "nothing readable");
    }

    public static void BadgesAreEarnedOnce()
    {
        var b = new CowboyCooling.Core.History.BadgeBook();
        Check(b.Award("ride", T0) && !b.Award("ride", T0), "once");
        Check(!b.Award("no-such-badge", T0), "unknown id");
        for (var d = 0; d < 6; d++) Check(b.SeeDay(T0.AddDays(d)).Count == 0, "not yet");
        Check(b.SeeDay(T0.AddDays(6)).SequenceEqual(new[] { "week" }), "Cool Week on day 7");
        b.Danger(T0.AddDays(6));
        for (var d = 7; d < 30; d++) b.SeeDay(T0.AddDays(d));
        Check(b.Earned.ContainsKey("boss") && !b.Earned.ContainsKey("month"), "Trail Boss at 30 days, Cool Month not after a Danger");
        var game = new CowboyCooling.Core.History.RodeoReport("g", T0, T0.AddHours(3), new() { new("CPU", 70, 60, 0) });
        Check(b.AfterRodeo(game, T0).SequenceEqual(new[] { "rodeo", "marathon", "ice" }), "rodeo badges");
        Check(CowboyCooling.Core.History.BadgeBook.All.Length == 10, "ten badges");
    }

    public static void BubbleShowsTemperatures()
    {
        var text = CowboyCooling.Core.Art.PixelFont.Normalize("CPU " + Temperature.Format(77, TempUnit.Celsius));
        Check(text.All(c => c == ' ' || CowboyCooling.Core.Art.PixelFont.Glyph(c) != CowboyCooling.Core.Art.PixelFont.Glyph('?') || c == '?'), "every character of a temperature has a glyph: " + text);
    }

    public static void VersionOrder()
    {
        Check(Versions.IsNewer("1.0.1", "1.0.0") && Versions.IsNewer("v1.1", "1.0.9") && !Versions.IsNewer("1.0.0", "1.0.0"), "numbers");
        Check(Versions.IsNewer("1.0.0", "1.0.0-beta") && !Versions.IsNewer("1.0.0-beta", "1.0.0"), "a test version is older");
        Check(Versions.IsNewer("1.0.0", "0.1.0"), "1.0 after 0.1");
    }

    public static void GameDetection()
    {
        Check(CowboyCooling.Core.History.RodeoTracker.IsGame(@"D:\SteamLibrary\steamapps\common\ELDEN RING\Game\eldenring.exe"), "steam game");
        Check(CowboyCooling.Core.History.RodeoTracker.IsGame(@"C:\Program Files\Epic Games\Fortnite\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe"), "epic game");
        Check(!CowboyCooling.Core.History.RodeoTracker.IsGame(@"C:\Program Files (x86)\Steam\steam.exe"), "steam itself");
        Check(!CowboyCooling.Core.History.RodeoTracker.IsGame(@"D:\SteamLibrary\steamapps\common\Some Game\UnityCrashHandler64.exe"), "crash handler");
        Check(!CowboyCooling.Core.History.RodeoTracker.IsGame(@"C:\Windows\notepad.exe"), "notepad");
        Check(CowboyCooling.Core.History.RodeoTracker.GameName(@"D:\x\eldenring.exe") == "eldenring", "name");
    }

    public static void RodeoReport()
    {
        var r = new CowboyCooling.Core.History.RodeoTracker();
        r.Begin("game", T0);
        for (var i = 0; i < 120; i++) r.Add("CPU", 60 + i % 10, i >= 110, T0.AddSeconds(i), 1);
        var report = r.End(T0.AddSeconds(120));
        Check(report is not null && report.Parts.Single().MaxC == 69 && report.Parts.Single().HotSeconds == 10, "report");
        r.Begin("short", T0);
        r.Add("CPU", 60, false, T0, 1);
        Check(r.End(T0.AddSeconds(30)) is null, "short sessions give no report");
    }
}

static class HolidayTests
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

    private static Holiday At(int y, int m, int d) => Holidays.Active(new DateOnly(y, m, d));

    public static void EasterDatesAreCorrect()
    {
        Check(new DateOnly(2025, 4, 20) == Holidays.EasterSunday(2025), "Holidays.EasterSunday(2025)");
        Check(new DateOnly(2026, 4, 5) == Holidays.EasterSunday(2026), "Holidays.EasterSunday(2026)");
        Check(new DateOnly(2027, 3, 28) == Holidays.EasterSunday(2027), "Holidays.EasterSunday(2027)");
        Check(new DateOnly(2038, 4, 25) == Holidays.EasterSunday(2038), "Holidays.EasterSunday(2038)");
        Check(new DateOnly(2285, 3, 22) == Holidays.EasterSunday(2285), "Holidays.EasterSunday(2285)");
    }

    public static void ThanksgivingIsFourthThursday()
    {
        Check(new DateOnly(2026, 11, 26) == Holidays.FourthThursdayOfNovember(2026), "Holidays.FourthThursdayOfNovember(2026)");
        Check(new DateOnly(2027, 11, 25) == Holidays.FourthThursdayOfNovember(2027), "Holidays.FourthThursdayOfNovember(2027)");
        Check(new DateOnly(2029, 11, 22) == Holidays.FourthThursdayOfNovember(2029), "Holidays.FourthThursdayOfNovember(2029)");
    }

    public static void WindowIsWeekBeforeToDayAfter()
    {
        Check(Holiday.None == At(2026, 10, 23), "Oct 23");
        Check(Holiday.Halloween == At(2026, 10, 24), "Oct 24");
        Check(Holiday.Halloween == At(2026, 11, 1), "Nov 1");
        Check(Holiday.None == At(2026, 11, 2), "Nov 2");
        Check(Holiday.July4 == At(2026, 7, 5), "Jul 5");
        Check(Holiday.None == At(2026, 7, 6), "Jul 6");
    }

    public static void ChristmasAndNewYearShareTheEndOfDecember()
    {
        Check(Holiday.Christmas == At(2026, 12, 18), "Dec 18");
        Check(Holiday.Christmas == At(2026, 12, 25), "Dec 25");
        Check(Holiday.Christmas == At(2026, 12, 26), "Dec 26");
        Check(Holiday.NewYear == At(2026, 12, 27), "Dec 27");
        Check(Holiday.NewYear == At(2027, 1, 2), "Jan 2");
        Check(Holiday.None == At(2027, 1, 3), "Jan 3");
    }

    public static void ThanksgivingAndEasterMove()
    {
        Check(Holiday.Thanksgiving == At(2026, 11, 27), "day after Thanksgiving 2026");
        Check(Holiday.None == At(2026, 11, 28), "two days after");
        Check(Holiday.Easter == At(2026, 3, 29), "week before Easter 2026");
        Check(Holiday.StPatrick == At(2027, 3, 18), "day after St. Patrick's 2027 (Easter Mar 28)");
        Check(Holiday.Easter == At(2027, 3, 21), "Easter week 2027");
    }

    public static void QuotesAreFirstPerson()
    {
        foreach (var h in Enum.GetValues<Holiday>())
            foreach (var q in Holidays.Quotes(h))
                Check(!q.Contains("Deputy", StringComparison.OrdinalIgnoreCase), $"{h}: Deputy speaks in the first person");
    }

    public static void EveryHolidayHasQuotes()
    {
        foreach (var h in Enum.GetValues<Holiday>().Where(h => h != Holiday.None))
            Check(Holidays.Quotes(h).Count >= 3, $"{h} quotes");
    }
}


static class CheckupTests
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
    static readonly CowboyCooling.Core.Alerts.ThresholdSet L = new(70, 85, 95);

    static CowboyCooling.Core.Checkup.CheckPart Part(string kind, double temp, double load, CowboyCooling.Core.Alerts.AlertLevel level) =>
        new(new CowboyCooling.Core.Sensors.MainPart("p" + kind, kind == "gpu" ? CowboyCooling.Core.Sensors.PartType.Gpu : CowboyCooling.Core.Sensors.PartType.Cpu, "Part", kind, "T", temp, load, null), level, L);

    static CowboyCooling.Core.Sensors.SensorReading Fan(CowboyCooling.Core.Sensors.PartType part, double rpm) =>
        new("f", part, "Board", "fan1", CowboyCooling.Core.Sensors.ValueType.Fan, "Fan #1", rpm, rpm, rpm);

    public static void AllClearWhenCool()
    {
        var f = CowboyCooling.Core.Checkup.CoolingCheckup.Run(new[] { Part("cpu", 45, 5, CowboyCooling.Core.Alerts.AlertLevel.Ok) }, new[] { Fan(CowboyCooling.Core.Sensors.PartType.Motherboard, 0) });
        Check(f.Count == 1 && f[0].Level == CowboyCooling.Core.Checkup.FindingLevel.Tip, "only the all-clear tip (stopped fan ignored when all is cool)");
    }

    public static void HotIdleCpuAndStoppedFan()
    {
        var f = CowboyCooling.Core.Checkup.CoolingCheckup.Run(new[] { Part("cpu", 80, 5, CowboyCooling.Core.Alerts.AlertLevel.Warm) }, new[] { Fan(CowboyCooling.Core.Sensors.PartType.Motherboard, 0) });
        Check(f.Any(x => x.Title.StartsWith("Fan stopped")), "stopped fan found");
        Check(f.Any(x => x.Title.Contains("not busy")), "hot idle CPU found");
    }

    public static void GpuZeroRpmIsNormalWhenCool()
    {
        var f = CowboyCooling.Core.Checkup.CoolingCheckup.Run(new[] { Part("gpu", 40, 2, CowboyCooling.Core.Alerts.AlertLevel.Ok), Part("cpu", 80, 5, CowboyCooling.Core.Alerts.AlertLevel.Warm) },
            new[] { Fan(CowboyCooling.Core.Sensors.PartType.Gpu, 0) });
        Check(!f.Any(x => x.Title.StartsWith("Fan stopped")), "GPU zero-RPM mode is not a problem");
    }

    public static void CheckupUsesTheGraphicsCardNotTheCpuGraphics()
    {
        var igpu = new CowboyCooling.Core.Checkup.CheckPart(new CowboyCooling.Core.Sensors.MainPart("igpu", CowboyCooling.Core.Sensors.PartType.Gpu, "AMD Radeon(TM) Graphics", "gpu", "GPU Core", 50, 5, null), CowboyCooling.Core.Alerts.AlertLevel.Ok, L);
        var card = new CowboyCooling.Core.Checkup.CheckPart(new CowboyCooling.Core.Sensors.MainPart("card", CowboyCooling.Core.Sensors.PartType.Gpu, "Some RTX card", "gpu", "GPU Core", 88, 99, null), CowboyCooling.Core.Alerts.AlertLevel.Hot, L);
        var readings = new CowboyCooling.Core.Sensors.SensorReading[]
        {
            new("card", CowboyCooling.Core.Sensors.PartType.Gpu, "Some RTX card", "f1", CowboyCooling.Core.Sensors.ValueType.Fan, "GPU Fan 1", 0, 0, 0),
            new("card", CowboyCooling.Core.Sensors.PartType.Gpu, "Some RTX card", "h1", CowboyCooling.Core.Sensors.ValueType.Temperature, "GPU Hot Spot", 100, 100, 100),
        };
        var f = CowboyCooling.Core.Checkup.CoolingCheckup.Run(new[] { igpu, card }, readings);
        Check(f.Any(x => x.Title.StartsWith("Fan stopped")), "stopped fan on the warm card found");
        Check(f.Any(x => x.Title.Contains("hot under load")), "the card is hot under load");
        Check(!f.Any(x => x.Title.Contains("hot spot")), "hot spot 100 vs card core 88 is no finding (not vs the CPU graphics at 50)");
    }

    public static void DangerComesFirst()
    {
        var f = CowboyCooling.Core.Checkup.CoolingCheckup.Run(new[] { Part("gpu", 97, 99, CowboyCooling.Core.Alerts.AlertLevel.Danger) }, System.Array.Empty<CowboyCooling.Core.Sensors.SensorReading>());
        Check(f[0].Level == CowboyCooling.Core.Checkup.FindingLevel.Urgent, "Danger first");
    }
}

static class FanTests
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

    public static void CurveInterpolates()
    {
        var c = CowboyCooling.Core.Fans.FanPresets.Balanced;
        Check(c.At(20) == 35, "below first point");
        Check(c.At(65) == 60, "between 60 and 70");
        Check(c.At(95) == 100, "above last point");
        foreach (var (_, curve, _) in CowboyCooling.Core.Fans.FanPresets.All) Check(curve.IsValid(), "presets are valid");
    }

    public static void SafetyRules()
    {
        var quiet = CowboyCooling.Core.Fans.FanPresets.Quiet;
        Check(CowboyCooling.Core.Fans.FanSafety.Target(quiet, 20, AlertLevel.Ok, "Fan #1") == 30, "never under 30 %");
        Check(CowboyCooling.Core.Fans.FanSafety.Target(quiet, 20, AlertLevel.Ok, "Pump") == 70, "pump never under 70 %");
        Check(CowboyCooling.Core.Fans.FanSafety.Target(quiet, 50, AlertLevel.Hot, "Fan #1") == 100, "full speed when Hot");
        Check(!new CowboyCooling.Core.Fans.FanCurve(new[] { new CowboyCooling.Core.Fans.FanPoint(40, 60), new CowboyCooling.Core.Fans.FanPoint(60, 40) }).IsValid(), "speed may not go down as temp goes up");
        Check(!CowboyCooling.Core.Fans.FanSafety.ShouldWrite(50, 51), "small change is not written");
        Check(CowboyCooling.Core.Fans.FanSafety.ShouldWrite(50, 53), "bigger change is written");
    }
}

static class StressTests
{
    static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
    static CowboyCooling.Core.Stress.StressStop Run(double sec, double? temp, double? rpm, int missing = 0) =>
        CowboyCooling.Core.Stress.StressRules.Check(new(sec, temp, 83, 90, new[] { rpm }), missing);

    public static void StopRules()
    {
        Check(Run(10, 60, 1500) == CowboyCooling.Core.Stress.StressStop.None, "normal: keep going");
        Check(Run(10, 83, 1500) == CowboyCooling.Core.Stress.StressStop.Hot, "Hot stops at once");
        Check(Run(10, 91, 1500) == CowboyCooling.Core.Stress.StressStop.Danger, "Danger stops at once");
        Check(Run(10, 50, 0) == CowboyCooling.Core.Stress.StressStop.None, "zero-RPM while cool is normal");
        Check(Run(10, 70, 0) == CowboyCooling.Core.Stress.StressStop.FanStopped, "stopped fan while warm");
        Check(Run(10, null, 1500, 1) == CowboyCooling.Core.Stress.StressStop.None, "one missing reading is allowed");
        Check(Run(10, null, 1500, 2) == CowboyCooling.Core.Stress.StressStop.NoTemperature, "never run blind");
        Check(Run(180, 70, 1500) == CowboyCooling.Core.Stress.StressStop.Done, "3 minutes");
    }
}

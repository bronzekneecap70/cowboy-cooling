using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.Sensors;
using ValueType = CowboyCooling.Core.Sensors.ValueType;

namespace CowboyCooling.Core.Checkup;

public enum FindingLevel { Tip, Check, Urgent }

/// <summary>One cooling problem (or tip) and the steps that fix it. The checkup only reads; it changes nothing.</summary>
public sealed record Finding(FindingLevel Level, string Title, string Why, IReadOnlyList<string> Steps);

/// <summary>A main part as the checkup sees it: the part, its level now, and its warning lines.</summary>
public sealed record CheckPart(MainPart Part, AlertLevel Level, ThresholdSet Lines);

/// <summary>
/// "Fix my cooling": looks at the values now and finds common cooling problems.
/// Rules are simple and safe. Each finding says why and gives steps that the user does by hand.
/// </summary>
public static class CoolingCheckup
{
    /// <summary>CPU load under this value counts as "not busy".</summary>
    public const double IdleLoad = 20;

    /// <summary>A GPU hot spot this much hotter than the GPU core is a sign of a cooler contact problem.</summary>
    public const double HotSpotGap = 25;

    public static IReadOnlyList<Finding> Run(IReadOnlyList<CheckPart> parts, IReadOnlyList<SensorReading> readings, Func<double, string>? format = null)
    {
        var F = format ?? (c => $"{c:0} °C");
        var found = new List<Finding>();
        var cpu = parts.FirstOrDefault(p => p.Part.Kind == "cpu");
        // The Graphics Card, not the graphics in the CPU (that one can come first in the list).
        var gpu = parts.FirstOrDefault(p => p.Part.Kind == "gpu" && !MainParts.IsBuiltInGraphics(p.Part.PartName))
                  ?? parts.FirstOrDefault(p => p.Part.Kind == "gpu");
        var anyWarm = parts.Any(p => p.Level >= AlertLevel.Warm);

        // 1. Danger anywhere: first aid.
        foreach (var p in parts.Where(p => p.Level == AlertLevel.Danger))
            found.Add(new Finding(FindingLevel.Urgent, $"{Name(p.Part)} is in Danger",
                $"It is at {F(p.Part.TempC ?? 0)}. The Danger line is {F(p.Lines.Danger)}. At this level the part slows down to protect itself, and it can shut down.",
                new[]
                {
                    "Save your work.",
                    "Close games and other heavy programs.",
                    "Look into the case: make sure that all fans turn.",
                    "If the temperature does not go down in a few minutes, shut down the PC and let it cool.",
                }));

        // 2. Fans that stop while parts are warm. Graphics card fans may stop when the card is cool (zero-RPM mode), so skip those then.
        foreach (var fan in readings.Where(r => r.Type == ValueType.Fan && r.Value is not null && r.Value < 1))
        {
            var gpuFan = fan.Part == PartType.Gpu;
            var card = gpuFan ? parts.FirstOrDefault(p => p.Part.Kind == "gpu" && p.Part.PartId == fan.PartId) ?? gpu : null;
            if (gpuFan && (card is null || card.Level < AlertLevel.Warm)) continue;
            if (!gpuFan && !anyWarm) continue;
            found.Add(new Finding(FindingLevel.Check, $"Fan stopped: {fan.Name}",
                gpuFan
                    ? "A Graphics Card fan shows 0 RPM while the card is warm."
                    : "This fan shows 0 RPM while a part is warm. It may be stopped, unplugged, or the header may report no fan.",
                gpuFan
                    ? new[] { "Look at the Graphics Card while a game runs: the fans must turn.", "If they do not turn, contact the card maker (warranty)." }
                    : new[]
                    {
                        "Shut down the PC and look at this fan. Make sure that the cable is connected to the motherboard.",
                        "Make sure that no cable or dust blocks the blades.",
                        "If no fan is connected to this header, you can ignore this line.",
                        "In the BIOS, make sure that this fan header is not set to 0 % or turned off.",
                    }));
        }

        // 3. CPU hot while not busy: usually the cooler, not the load.
        if (cpu is { Part: { TempC: { } ct, LoadPercent: { } cl } } && cl < IdleLoad && cpu.Level >= AlertLevel.Warm)
            found.Add(new Finding(FindingLevel.Check, "CPU is warm while it is not busy",
                $"The CPU is at {F(ct)} with only {cl:0} % load. A CPU that is not busy is usually much cooler. The cooler may not move enough heat.",
                new[]
                {
                    "Make sure that the CPU cooler fan (or the pump of a liquid cooler) turns.",
                    "Clean the dust from the cooler fins and the fan.",
                    "Make sure that the cooler is tight on the CPU. A loose cooler moves little heat.",
                    "If the thermal paste is more than 3 to 5 years old, replace it.",
                    "In the BIOS, look at the CPU fan curve. Make sure that the fan speeds up when the CPU gets warm.",
                }));

        // 4. CPU or graphics card hot under load: airflow.
        foreach (var p in new[] { cpu, gpu })
            if (p is { Level: AlertLevel.Hot } && (p.Part.LoadPercent ?? 100) >= IdleLoad)
                found.Add(new Finding(FindingLevel.Check, $"{Name(p.Part)} gets hot under load",
                    $"It is at {F(p.Part.TempC ?? 0)} while it works hard. The case may not move enough air.",
                    new[]
                    {
                        "Clean the dust filters and the fans of the case.",
                        "Make sure that the front fans pull air in and the back and top fans push air out.",
                        "Give the case space: keep 10 cm or more free at the front, back and top.",
                        "In the BIOS, set the case fans to speed up when the CPU or the system gets warm.",
                        p.Part.Kind == "gpu" ? "In the game, set a frame rate limit. This lowers the load and the heat." : "Close programs that you do not use.",
                    }));

        // 5. GPU hot spot far above the core.
        if (gpu?.Part.TempC is { } core)
            foreach (var hs in readings.Where(r => r.Part == PartType.Gpu && r.PartId == gpu.Part.PartId && r.Type == ValueType.Temperature && r.Value is not null
                                                   && r.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase)))
                if (hs.Value!.Value - core >= HotSpotGap)
                    found.Add(new Finding(FindingLevel.Check, "Graphics Card hot spot is much hotter than the core",
                        $"The hot spot is {F(hs.Value!.Value)} and the core is {F(core)}. A gap of {HotSpotGap:0} °C ({HotSpotGap * 9 / 5:0} °F) or more can mean that the cooler does not touch the chip well.",
                        new[]
                        {
                            "Watch the gap in a game for a few minutes. A short jump is normal.",
                            "If the gap stays large, contact the card maker. The card may need new paste or pads (warranty).",
                            "Do not open the card yourself if it is under warranty.",
                        }));

        // 6. Drives.
        foreach (var p in parts.Where(p => p.Part.Kind is "nvme" or "hdd" && p.Level is AlertLevel.Warm or AlertLevel.Hot))
            found.Add(new Finding(FindingLevel.Check, $"Drive is warm: {p.Part.PartName}",
                $"It is at {F(p.Part.TempC ?? 0)}. Warm drives can slow down to protect themselves.",
                p.Part.Kind == "nvme"
                    ? new[] { "Use the M.2 heatsink of the motherboard, if it has one. Remove the plastic film from the thermal pad.", "Make sure that air from a case fan moves over the drive area.", "Keep the drive away from the hot air of the Graphics Card, if the board has another M.2 slot." }
                    : new[] { "Make sure that the drive cage has a fan in front of it.", "Leave space between drives." }));

        if (found.Count == 0)
            found.Add(new Finding(FindingLevel.Tip, "All clear, partner",
                "I found no cooling problems now. Look again while you play a game: problems show up under load.",
                new[] { "Clean the dust from the filters and fans every 3 to 6 months.", "Replace the CPU thermal paste every 3 to 5 years." }));
        return found;
    }

    private static string Name(MainPart p) => p.Kind switch
    {
        "cpu" => "CPU",
        "gpu" => "Graphics Card",
        _ => p.PartName,
    };
}

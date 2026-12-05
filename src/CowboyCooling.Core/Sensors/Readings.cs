namespace CowboyCooling.Core.Sensors;

/// <summary>The type of a part, as the sensor library reports it (simplified).</summary>
public enum PartType { Cpu, Gpu, Memory, Motherboard, Storage, Controller, Other }

/// <summary>The type of a value.</summary>
public enum ValueType { Temperature, Load, Clock, Fan, Power, Voltage, Data, Level, Other }

/// <summary>One sensor value at one moment. Min and Max are since the program started.</summary>
public sealed record SensorReading(
    string PartId, PartType Part, string PartName,
    string SensorId, ValueType Type, string Name,
    double? Value, double? Min, double? Max);

/// <summary>One main part for the Dashboard: the temperature that matters most, and its load.</summary>
public sealed record MainPart(
    string PartId, PartType Part, string PartName, string Kind, string SensorName,
    double? TempC, double? LoadPercent, double? ReportedMaxC);

/// <summary>Picks the one temperature that matters for each part (for example "CPU Package" for a CPU).</summary>
public static class MainParts
{
    // In order of preference. Names as LibreHardwareMonitor reports them.
    private static readonly string[] CpuTemps = { "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)", "Core Average", "Core Max" };
    private static readonly string[] GpuTemps = { "GPU Core" };
    private static readonly string[] StorageTemps = { "Composite Temperature", "Temperature", "Temperature 1" };

    public static IReadOnlyList<MainPart> Pick(IEnumerable<SensorReading> readings)
    {
        var result = new List<MainPart>();
        foreach (var part in readings.GroupBy(r => r.PartId))
        {
            var list = part.ToList();
            var first = list[0];
            switch (first.Part)
            {
                case PartType.Cpu:
                    result.Add(Make(list, "cpu", CpuTemps, "CPU Total", ReportedCpuMax(list)));
                    break;
                case PartType.Gpu:
                    result.Add(Make(list, "gpu", GpuTemps, "GPU Core", null));
                    break;
                case PartType.Storage:
                    var kind = first.PartName.Contains("NVMe", StringComparison.OrdinalIgnoreCase)
                               || list.Any(r => r.Name.StartsWith("Composite", StringComparison.OrdinalIgnoreCase))
                        ? "nvme" : "hdd";
                    if (IsSsdName(first.PartName) && kind == "hdd") kind = "nvme"; // SATA SSDs use the SSD lines
                    result.Add(Make(list, kind, StorageTemps, "Used Space", null));
                    break;
            }
        }
        return result;
    }

    /// <summary>Other GPU temperatures with their own warning lines (hot spot, memory).</summary>
    public static IEnumerable<(SensorReading Reading, string Kind)> GpuExtras(IEnumerable<SensorReading> readings)
    {
        foreach (var r in readings.Where(r => r.Part == PartType.Gpu && r.Type == ValueType.Temperature))
        {
            if (r.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase)) yield return (r, "gpuHotSpot");
            else if (r.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase)) yield return (r, "gpuMemory");
        }
    }

    /// <summary>
    /// A temperature of 0 °C or less is not a real reading: Windows gives 0 when the program may not read the sensor
    /// (for example the CPU without admin rights). Such a part shows "no temperature", never "0 °C OK".
    /// </summary>
    public static bool IsReal(double? tempC) => tempC is > 0 and < 150;

    /// <summary>
    /// True for graphics that are built into the CPU (for example "AMD Radeon(TM) Graphics" or "Intel(R) UHD Graphics"),
    /// so the Dashboard can name them apart from the graphics card.
    /// </summary>
    public static bool IsBuiltInGraphics(string name)
    {
        var n = name.Trim();
        if (n.Contains("Radeon", StringComparison.OrdinalIgnoreCase))
            return n.EndsWith("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase)
                || n.EndsWith("Radeon Graphics", StringComparison.OrdinalIgnoreCase)
                || System.Text.RegularExpressions.Regex.IsMatch(n, @"Radeon\s*(\(TM\)\s*)?(Vega\s*\d*|\d{3}M)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (n.Contains("Intel", StringComparison.OrdinalIgnoreCase))
            return n.Contains("UHD", StringComparison.OrdinalIgnoreCase) || n.Contains("Iris", StringComparison.OrdinalIgnoreCase)
                || n.Contains("HD Graphics", StringComparison.OrdinalIgnoreCase)
                || (n.EndsWith("Graphics", StringComparison.OrdinalIgnoreCase) && !n.Contains("Arc", StringComparison.OrdinalIgnoreCase));
        return false;
    }

    private static bool IsSsdName(string name) =>
        name.Contains("SSD", StringComparison.OrdinalIgnoreCase) || name.Contains("Solid", StringComparison.OrdinalIgnoreCase);

    // Intel gives no TjMax sensor, only "CPU Core #N Distance to TjMax" (the gap to the limit, not the limit).
    // TjMax = core temperature + its distance. A result outside 80-115 °C is not trusted: the general lines apply.
    private static double? ReportedCpuMax(List<SensorReading> list)
    {
        const string suffix = " Distance to TjMax";
        foreach (var d in list.Where(r => r.Type == ValueType.Temperature && r.Value is >= 0 and < 150
                                          && r.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
        {
            var coreName = d.Name[..^suffix.Length];
            var core = list.FirstOrDefault(r => r.Type == ValueType.Temperature && r.Name.Equals(coreName, StringComparison.OrdinalIgnoreCase) && IsReal(r.Value));
            if (core is null) continue;
            var tjMax = Math.Round(core.Value!.Value + d.Value!.Value);
            return tjMax is >= 80 and <= 115 ? tjMax : null;
        }
        return null;
    }

    private static MainPart Make(List<SensorReading> list, string kind, string[] tempNames, string loadName, double? reportedMax)
    {
        var first = list[0];
        SensorReading? temp = null;
        foreach (var name in tempNames)
        {
            temp = list.FirstOrDefault(r => r.Type == ValueType.Temperature && r.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && IsReal(r.Value));
            if (temp is not null) break;
        }
        temp ??= list.FirstOrDefault(r => r.Type == ValueType.Temperature && IsReal(r.Value)
                                          && !r.Name.Contains("TjMax", StringComparison.OrdinalIgnoreCase)
                                          && !r.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase));
        var load = list.FirstOrDefault(r => r.Type == ValueType.Load && r.Name.Equals(loadName, StringComparison.OrdinalIgnoreCase))?.Value;
        return new MainPart(first.PartId, first.Part, first.PartName, kind, temp?.Name ?? "", temp?.Value, load, reportedMax);
    }
}

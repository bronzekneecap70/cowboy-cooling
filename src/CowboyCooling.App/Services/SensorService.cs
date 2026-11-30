using System.Security.Principal;
using CowboyCooling.Core.Sensors;
using LibreHardwareMonitor.Hardware;
using ValueType = CowboyCooling.Core.Sensors.ValueType;

namespace CowboyCooling.App.Services;

/// <summary>
/// Reads the PC's sensors with LibreHardwareMonitor. READ ONLY: it never sets a fan, clock or voltage.
/// Without admin rights, Windows does not let the library read the CPU temperature and most motherboard
/// sensors; the graphics card and the drives work without admin.
/// </summary>
public sealed class SensorService : IDisposable
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMemoryEnabled = true,
        IsMotherboardEnabled = true,
        IsStorageEnabled = true,
        IsControllerEnabled = true,
    };
    private readonly object _lock = new();
    private bool _open;

    public static bool IsAdmin
    {
        get
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Opens the library (slow: a few seconds). Call from a background thread.</summary>
    public void Open()
    {
        lock (_lock)
        {
            if (_open) return;
            _computer.Open();
            _open = true;
        }
    }

    /// <summary>Reads every sensor once. Call from a background thread.</summary>
    public IReadOnlyList<SensorReading> Read()
    {
        var list = new List<SensorReading>();
        lock (_lock)
        {
            if (!_open) return list;
            foreach (var hw in _computer.Hardware)
                Collect(hw, Map(hw.HardwareType), hw.Name, hw.Identifier.ToString(), list);
        }
        return list;
    }

    /// <summary>The parts list for "My parts": part type, name, and the values that describe it.</summary>
    public IReadOnlyList<(PartType Type, string Name)> Parts()
    {
        lock (_lock)
        {
            if (!_open) return Array.Empty<(PartType, string)>();
            return _computer.Hardware.Select(h => (Map(h.HardwareType), h.Name)).ToList();
        }
    }

    private static void Collect(IHardware hw, PartType part, string partName, string partId, List<SensorReading> list)
    {
        hw.Update();
        foreach (var s in hw.Sensors)
        {
            list.Add(new SensorReading(partId, part, partName, s.Identifier.ToString(), Map(s.SensorType), s.Name,
                Valid(s.Value), Valid(s.Min), Valid(s.Max)));
        }
        // Fans and board temps are on a sub-part (the Super I/O chip) of the motherboard.
        foreach (var sub in hw.SubHardware)
            Collect(sub, part, partName, partId, list);
    }

    private static double? Valid(float? v) => v is { } f && !float.IsNaN(f) && !float.IsInfinity(f) ? Math.Round(f, 1) : null;

    private static PartType Map(HardwareType t) => t switch
    {
        HardwareType.Cpu => PartType.Cpu,
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => PartType.Gpu,
        HardwareType.Memory => PartType.Memory,
        HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.EmbeddedController => PartType.Motherboard,
        HardwareType.Storage => PartType.Storage,
        HardwareType.Cooler or HardwareType.Psu => PartType.Controller,
        _ => PartType.Other,
    };

    private static ValueType Map(SensorType t) => t switch
    {
        SensorType.Temperature => ValueType.Temperature,
        SensorType.Load => ValueType.Load,
        SensorType.Clock => ValueType.Clock,
        SensorType.Fan => ValueType.Fan,
        SensorType.Power => ValueType.Power,
        SensorType.Voltage => ValueType.Voltage,
        SensorType.Data or SensorType.SmallData => ValueType.Data,
        SensorType.Level => ValueType.Level,
        _ => ValueType.Other,
    };

    public void Dispose()
    {
        lock (_lock)
        {
            if (_open) _computer.Close();
            _open = false;
        }
    }
}

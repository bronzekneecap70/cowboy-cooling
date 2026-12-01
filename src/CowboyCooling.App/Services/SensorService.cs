using System.Security.Principal;
using CowboyCooling.Core.Sensors;
using LibreHardwareMonitor.Hardware;
using ValueType = CowboyCooling.Core.Sensors.ValueType;

namespace CowboyCooling.App.Services;

/// <summary>
/// Reads the PC's sensors with LibreHardwareMonitor. It never sets a clock or voltage. It sets fan speeds
/// only through <see cref="SetFan"/>, which the program calls only after the user clicked Yes (owner rule 2026-11-30),
/// and <see cref="ReleaseFans"/> gives every fan back to the BIOS (automatic) control.
/// Without admin rights, Windows does not let the library read the CPU temperature and most motherboard
/// sensors; the graphics card and the drives work without admin.
/// </summary>
/// <summary>A fan that the program may control. Percent is the speed now; Controlled is true while the program sets it.</summary>
public sealed record FanInfo(string Id, string Name, PartType Part, string PartName, double? Percent, double? Rpm, bool Supported, bool Controlled);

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

    /// <summary>
    /// LibreHardwareMonitor reads CPU and motherboard sensors through the free PawnIO driver (pawnio.eu).
    /// Cowboy Cooling never installs a driver; it only checks if PawnIO is installed and tells the user.
    /// </summary>
    public static bool HasPawnIo
    {
        get
        {
            try
            {
                using var key = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64)
                    .OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
                return key is not null;
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException) { return false; }
        }
    }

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

    /// <summary>The parts list for "My Parts": part type, name, and the values that describe it.</summary>
    public IReadOnlyList<(PartType Type, string Name)> Parts()
    {
        lock (_lock)
        {
            if (!_open) return Array.Empty<(PartType, string)>();
            return _computer.Hardware.Select(h => (Map(h.HardwareType), h.Name)).ToList();
        }
    }

    /// <summary>Health of each drive (SSD, NVMe, hard disk) from the drive's own SMART data. Read only. SATA drives need admin rights.</summary>
    public IReadOnlyList<DriveHealthInfo> DriveHealth()
    {
        var list = new List<DriveHealthInfo>();
        lock (_lock)
        {
            if (!_open) return list;
            foreach (var hw in _computer.Hardware)
            {
                if (hw is not LibreHardwareMonitor.Hardware.Storage.StorageDevice device) continue;
                try
                {
                    var storage = device.Storage;
                    var smart = storage.Smart;
                    var verdict = smart.DiskStatus switch
                    {
                        DiskInfoToolkit.Enums.Interop.DiskStatus.Good => DriveVerdict.Good,
                        DiskInfoToolkit.Enums.Interop.DiskStatus.Caution => DriveVerdict.Caution,
                        DiskInfoToolkit.Enums.Interop.DiskStatus.Bad => DriveVerdict.Bad,
                        _ => DriveVerdict.Unknown,
                    };
                    double? life = smart.Life is { } l && l >= 0 && l <= 100 ? l : null;
                    var raws = new Dictionary<int, ulong>();
                    foreach (var a in smart.SmartAttributes ?? new())
                        raws[a.Attribute.ID] = Raw(a.Attribute.RawValue);
                    list.Add(new DriveHealthInfo(hw.Identifier.ToString(), hw.Name, storage.IsNVMe, storage.IsSSD, verdict, life, raws));
                }
                catch (Exception ex) { Log.Warn("Drive health not readable: " + ex.Message); }
            }
        }
        return list;
    }

    /// <summary>SMART raw values are 6 bytes, low byte first. Most counters use only the low 4.</summary>
    private static ulong Raw(byte[] bytes)
    {
        ulong v = 0;
        for (var i = Math.Min(bytes.Length, 6) - 1; i >= 0; i--) v = v << 8 | bytes[i];
        return v;
    }

    // ---------- Fan control ----------

    private readonly HashSet<string> _touched = new();

    /// <summary>Every fan that the library can control (sensor type "Control"), with its speed and RPM.</summary>
    public IReadOnlyList<FanInfo> Fans()
    {
        var list = new List<FanInfo>();
        lock (_lock)
        {
            if (!_open) return list;
            foreach (var hw in _computer.Hardware) CollectFans(hw, Map(hw.HardwareType), hw.Name, list);
        }
        return list;
    }

    private void CollectFans(IHardware hw, PartType part, string partName, List<FanInfo> list)
    {
        foreach (var s in hw.Sensors.Where(s => s.SensorType == SensorType.Control))
        {
            var rpm = hw.Sensors.FirstOrDefault(f => f.SensorType == SensorType.Fan && f.Index == s.Index);
            var supported = s.Control is { } c && c.MaxSoftwareValue > c.MinSoftwareValue;
            var name = rpm?.Name ?? s.Name;
            list.Add(new FanInfo(s.Identifier.ToString(), name, part, partName, Valid(s.Value), rpm is null ? null : Valid(rpm.Value),
                supported, s.Control?.ControlMode == ControlMode.Software && _touched.Contains(s.Identifier.ToString())));
        }
        foreach (var sub in hw.SubHardware) CollectFans(sub, part, partName, list);
    }

    private ISensor? FindControl(string id)
    {
        IEnumerable<IHardware> All(IHardware h) => new[] { h }.Concat(h.SubHardware.SelectMany(All));
        return _computer.Hardware.SelectMany(All).SelectMany(h => h.Sensors)
            .FirstOrDefault(s => s.SensorType == SensorType.Control && s.Identifier.ToString() == id);
    }

    /// <summary>Sets one fan to a speed in %. Only call after the user agreed. Returns false if the fan cannot be set.</summary>
    public bool SetFan(string id, double percent)
    {
        lock (_lock)
        {
            if (!_open || FindControl(id)?.Control is not { } c) return false;
            try
            {
                c.SetSoftware((float)Math.Clamp(percent, c.MinSoftwareValue, c.MaxSoftwareValue));
                _touched.Add(id);
                return true;
            }
            catch (Exception) { return false; }
        }
    }

    /// <summary>Gives one fan back to the BIOS (automatic) control.</summary>
    public void ReleaseFan(string id)
    {
        lock (_lock)
        {
            if (!_open) return;
            try { FindControl(id)?.Control?.SetDefault(); } catch (Exception) { }
            _touched.Remove(id);
        }
    }

    /// <summary>Gives every fan that the program changed back to the BIOS. Safe to call many times (close, crash, log off).</summary>
    public void ReleaseFans()
    {
        lock (_lock)
        {
            if (!_open) return;
            foreach (var id in _touched.ToList())
                try { FindControl(id)?.Control?.SetDefault(); } catch (Exception) { }
            _touched.Clear();
        }
    }

    public bool AnyFanChanged { get { lock (_lock) return _touched.Count > 0; } }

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
            if (_open)
            {
                foreach (var id in _touched.ToList())
                    try { FindControl(id)?.Control?.SetDefault(); } catch (Exception) { }
                _touched.Clear();
                _computer.Close();
            }
            _open = false;
        }
    }
}

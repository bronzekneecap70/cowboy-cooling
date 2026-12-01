using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CowboyCooling.App.Services;

/// <summary>
/// Finds the drive letters (C:, D:, ...) on each physical disk, so a drive shows as "C: drive" and not only "SSD".
/// It asks Windows which disk number each letter is on (IOCTL_STORAGE_GET_DEVICE_NUMBER). No admin rights needed:
/// the volume is opened without read or write access. LibreHardwareMonitor names its drives by the same disk number
/// ("/nvme/0", "/hdd/1").
/// </summary>
public static class DriveLetters
{
    private const uint IoctlStorageGetDeviceNumber = 0x002D1080;
    private static Dictionary<int, List<string>> _byDisk = new();
    private static DateTime _read = DateTime.MinValue;

    /// <summary>The letters on the disk of this LibreHardwareMonitor part id, for example "C:" or "D: E:". Null when unknown.</summary>
    public static string? ForPart(string partId)
    {
        var last = partId.TrimEnd('/').Split('/').LastOrDefault();
        if (!int.TryParse(last, out var disk)) return null;
        if (DateTime.Now - _read > TimeSpan.FromMinutes(1)) Refresh();
        return _byDisk.TryGetValue(disk, out var letters) && letters.Count > 0 ? string.Join(" ", letters) : null;
    }

    private static void Refresh()
    {
        _read = DateTime.Now;
        var map = new Dictionary<int, List<string>>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
            var letter = drive.Name.TrimEnd('\\');
            if (DiskNumber(letter) is not { } disk) continue;
            if (!map.TryGetValue(disk, out var list)) map[disk] = list = new List<string>();
            list.Add(letter);
        }
        foreach (var list in map.Values) list.Sort(StringComparer.OrdinalIgnoreCase);
        _byDisk = map;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StorageDeviceNumber { public uint DeviceType; public uint DeviceNumber; public uint PartitionNumber; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr inBuffer, uint inSize,
        out StorageDeviceNumber outBuffer, uint outSize, out uint returned, IntPtr overlapped);

    private static int? DiskNumber(string letter)
    {
        using var handle = CreateFile(@"\\.\" + letter, 0, 3 /* read + write sharing */, IntPtr.Zero, 3 /* open existing */, 0, IntPtr.Zero);
        if (handle.IsInvalid) return null;
        return DeviceIoControl(handle, IoctlStorageGetDeviceNumber, IntPtr.Zero, 0, out var number,
            (uint)Marshal.SizeOf<StorageDeviceNumber>(), out _, IntPtr.Zero) ? (int)number.DeviceNumber : null;
    }
}

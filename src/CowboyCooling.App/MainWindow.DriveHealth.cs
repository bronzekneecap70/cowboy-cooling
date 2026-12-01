using CowboyCooling.App.Services;
using CowboyCooling.Core.Sensors;

namespace CowboyCooling.App;

/// <summary>Drive health for every drive (roadmap part 5): NVMe, SATA SSD and hard disk. Read only.</summary>
public partial class MainWindow
{
    private IReadOnlyList<DriveHealthInfo> _driveHealth = Array.Empty<DriveHealthInfo>();
    private DateTime _driveHealthAt = DateTime.MinValue;
    private readonly HashSet<string> _driveWarned = new();

    /// <summary>The health of one drive. nvmeProblem: the NVMe spare or wear values already show a problem.</summary>
    private DriveHealthResult HealthOf(string partId, bool nvmeProblem)
    {
        var info = _driveHealth.FirstOrDefault(h => h.PartId == partId);
        var result = info is null ? new DriveHealthResult(DriveVerdict.Unknown, Array.Empty<string>()) : DriveHealthCheck.Evaluate(info);
        if (nvmeProblem && result.Level < DriveVerdict.Bad)
            result = new DriveHealthResult(DriveVerdict.Bad, result.Reasons.Append("The drive's spare space is used up or its write life is at the end.").ToList());
        return result;
    }

    /// <summary>Deputy speaks one time per drive and session when a drive needs a check.</summary>
    private void WarnDriveHealth()
    {
        foreach (var info in _driveHealth)
        {
            var result = DriveHealthCheck.Evaluate(info);
            if (result.Level < DriveVerdict.Caution || !_driveWarned.Add(info.PartId)) continue;
            var name = DriveLetters.ForPart(info.PartId) is { } letters ? letters + " drive" : info.Name;
            Log.Warn($"Drive health {result.Level}: {result.Reasons.Count} reasons");
            Corner.Say(result.Level == DriveVerdict.Bad
                ? $"Partner, your {name} reports trouble. Back up your files soon. Details are in Drive Health."
                : $"Your {name} shows early signs of wear, partner. Back up your important files. Details are in Drive Health.");
        }
    }
}

using System.Windows;
using System.Windows.Controls;
using CowboyCooling.App.Services;

namespace CowboyCooling.App;

/// <summary>Check for Updates (Settings > About) and the quiet check at start. Nothing is downloaded without a yes.</summary>
public partial class MainWindow
{
    private ProgramRelease? _newRelease;
    private bool _updating;

    /// <summary>After an update: the new copy closes the old one and says hello. When Online: one quiet check at start.</summary>
    private async Task StartUpdateChecksAsync()
    {
        if (ProgramUpdate.JustUpdated)
        {
            ProgramUpdate.CleanUpAfterUpdate();
            Corner.Say($"All saddled up, partner. You now ride version {ProgramUpdate.Current}.");
            return;
        }
        if (!Network.CanUse || ShotsMode) return;
        try
        {
            if (await ProgramUpdate.CheckAsync() is { } r && ProgramUpdate.IsNewer(r))
            {
                _newRelease = r;
                Log.Info($"Update {r.Version} is ready");
                Corner.Say($"A new Cowboy Cooling is ready: version {r.Version}. Click the gear, then About, when you want it. I download nothing without your yes.");
                if (_page?.Name == "Settings") RenderSelected();
            }
        }
        catch (RelayException) { /* quiet: the user can check by hand */ }
    }

    private Button UpdateButton()
    {
        var b = new Button
        {
            Content = _newRelease is { } r ? $"Update to {r.Version}" : "Check for Updates",
            Style = (Style)FindResource(_newRelease is null ? "GhostButton" : "MainButton"),
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0),
            ToolTip = "I ask the family relay for the newest version. I send only the request, nothing about your PC. I download nothing without your yes.",
            IsEnabled = !_updating,
        };
        b.Click += async (_, _) => await CheckForUpdatesAsync();
        return b;
    }

    private async Task CheckForUpdatesAsync()
    {
        if (!Network.Check(this, "check for updates")) return;
        try
        {
            var r = _newRelease ?? await ProgramUpdate.CheckAsync();
            if (r is null || !ProgramUpdate.IsNewer(r))
            {
                MessageDialog.Show(this, "No update", $"You have the newest version ({ProgramUpdate.Current}).");
                return;
            }
            _newRelease = r;
            if (!MessageDialog.Ask(this, "Update Cowboy Cooling?",
                    $"Version {r.Version} is ready (you have {ProgramUpdate.Current}). I download it, check it, replace this program and start the new version. The old window then closes by itself. Your settings and history stay.",
                    "Yes, update", "Not now"))
                return;
            _updating = true;
            RenderSelected();
            Corner.Say("Downloading the new version, partner. Hold your horses.");
            await ProgramUpdate.InstallAsync(r, null);
            PrepareProgramExit();
            Application.Current.Shutdown();
        }
        catch (UpdateException ex)
        {
            Log.Warn("Update failed: " + ex.Message);
            if (MessageDialog.Ask(this, "Update not done", ex.Installed ? ex.Message : ex.Message + "\n\nNothing was changed.", "Open the download page", "Close"))
                ProgramUpdate.OpenDownloadPage();
        }
        catch (RelayException ex) { MessageDialog.Show(this, "Update check failed", ex.Message); }
        finally
        {
            _updating = false;
            if (!_exitConfirmed) RenderSelected(); // the update button works again after a failed update
        }
    }
}

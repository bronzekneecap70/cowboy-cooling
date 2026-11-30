using System.IO;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Windows;
using CowboyCooling.App;

namespace CowboyCooling.App.Services;

/// <summary>
/// The network switch (the same as in Settings Sensei). The first start is Offline. The user turns it on and off with the Online button,
/// and this copy of the program remembers the choice for the next start. When it is Offline, or when Windows has no network, the program makes no
/// connections at all and works from its own general data.
/// </summary>
public static class Network
{
    private static string SettingsFile => Path.Combine(AppData.Folder, "network.json");

    private static bool _enabled = LoadEnabled();

    /// <summary>Raised on the UI thread when the switch or the connection changes.</summary>
    public static event Action? Changed;

    static Network()
    {
        NetworkChange.NetworkAvailabilityChanged += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(() => Changed?.Invoke());
    }

    /// <summary>The user's switch: true is Online.</summary>
    public static bool Enabled => _enabled;

    /// <summary>Windows has a network connection.</summary>
    public static bool Connected
    {
        get
        {
            try { return NetworkInterface.GetIsNetworkAvailable(); }
            catch (NetworkInformationException) { return false; }
        }
    }

    /// <summary>The program can go online now.</summary>
    public static bool CanUse => _enabled && Connected;

    /// <summary>Why the program cannot go online now, or null when he can.</summary>
    public static string? WhyOffline =>
        !_enabled ? "Cowboy Cooling is set to Offline. Click the Offline button at the top left to go online."
        : !Connected ? "There is no internet connection. Cowboy Cooling uses its general data until the connection is back."
        : null;

    public static void SetEnabled(bool on)
    {
        if (_enabled == on) return;
        _enabled = on;
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { online = on, copy = CopyId }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Changed?.Invoke();
    }

    /// <summary>
    /// The first start of a copy of the program is Offline. After that, this copy keeps the user's last choice.
    /// A fresh download is a new copy (a new file location), so it starts Offline again. A self-update keeps the
    /// location, so it keeps the choice.
    /// </summary>
    private static bool LoadEnabled()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return false;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsFile));
            var root = doc.RootElement;
            return root.TryGetProperty("online", out var v) && v.ValueKind == JsonValueKind.True
                && root.TryGetProperty("copy", out var c) && c.GetString() == CopyId;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    /// <summary>
    /// A short fingerprint of where this CowboyCooling.exe is (a hash, so the folder name and the
    /// Windows user name are not written to the file). It stays on this PC.
    /// </summary>
    private static string CopyId
    {
        get
        {
            var path = (Environment.ProcessPath ?? "").ToLowerInvariant();
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path));
            return Convert.ToHexString(hash, 0, 8);
        }
    }

    /// <summary>Shows why the program cannot go online and returns false; returns true when it can.</summary>
    public static bool Check(Window owner, string what)
    {
        if (WhyOffline is not { } why) return true;
        MessageDialog.Show(owner, _enabled ? "No internet connection." : "Cowboy Cooling is offline.",
            $"I need the internet to {what}.\n\n{why}");
        return false;
    }
}

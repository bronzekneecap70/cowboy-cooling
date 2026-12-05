using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using CowboyCooling.Core;

namespace CowboyCooling.App.Services;

/// <summary>A message for the user when the program cannot update itself.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>True when the new version is already in place (only its start failed).</summary>
    public bool Installed { get; init; }
}

/// <summary>The newest release, as the relay reports it.</summary>
public sealed record ProgramRelease(string Version, string? Sha256, long? Size);

/// <summary>
/// Newer program versions through the family relay (/cc/version, /cc/download). Only after the user's yes:
/// download, SHA-256 check, swap the .exe, start the new copy. The new copy closes the old one (ground rule 14).
/// Nothing about the PC is sent.
/// </summary>
public static class ProgramUpdate
{
    public const string OldSuffix = ".old";
    public const string UpdatedArgument = "--updated";
    private const string TempSuffix = ".update";

    public static string Current
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    public static bool JustUpdated => Environment.GetCommandLineArgs().Contains(UpdatedArgument, StringComparer.OrdinalIgnoreCase);

    public static string DownloadPageUrl => Relay.BaseUrl + "/cc/releases";

    /// <summary>The newest release, or null when there is none yet. Throws <see cref="RelayException"/> when offline.</summary>
    public static async Task<ProgramRelease?> CheckAsync()
    {
        string json;
        try { json = await Relay.GetAsync("/cc/version"); }
        catch (RelayException ex) when (ex.NotFound) { return null; }
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var version = root.GetProperty("version").GetString() ?? throw new InvalidDataException();
            var sha = root.TryGetProperty("sha256", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()!.ToLowerInvariant() : null;
            long? size = root.TryGetProperty("size", out var z) && z.ValueKind == JsonValueKind.Number ? z.GetInt64() : null;
            return new ProgramRelease(version, sha, size);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or KeyNotFoundException or InvalidOperationException)
        {
            throw new RelayException("The relay sent a damaged version answer.", ex);
        }
    }

    public static bool IsNewer(ProgramRelease release) => Versions.IsNewer(release.Version, Current);

    public static void OpenDownloadPage() => Process.Start(new ProcessStartInfo(DownloadPageUrl) { UseShellExecute = true });

    /// <summary>Downloads, checks and installs the release, then starts the new copy. Throws <see cref="UpdateException"/>; then nothing is changed.</summary>
    public static async Task InstallAsync(ProgramRelease release, IProgress<double>? progress)
    {
        var exe = Environment.ProcessPath ?? throw new UpdateException("I cannot find my own file, so I cannot replace it.");
        var dir = Path.GetDirectoryName(exe)!;
        if (release.Sha256 is null)
            throw new UpdateException("The relay gave no checksum for this version, so I cannot check the download. I never install a file that I cannot check.");
        if (!CanWrite(dir))
            throw new UpdateException($"I am in a folder that Windows protects ({dir}). Move CowboyCooling.exe to your Desktop or Documents and try again, or download the new version.");

        var temp = exe + TempSuffix;
        try { await DownloadAsync(temp, release, progress); }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            throw new UpdateException(ex is OperationCanceledException
                ? "The download took too long and stopped. Check your internet connection and try again."
                : "I could not download the new version. Check your internet connection and try again.", ex);
        }

        // Make the start of the new copy ready BEFORE the swap: after it, this program's own file is the new version,
        // and parts of .NET that load late would come from the wrong file.
        var start = new ProcessStartInfo(exe, UpdatedArgument) { UseShellExecute = true, WorkingDirectory = dir };
        using (Process.GetCurrentProcess()) { }

        // Windows does not let a running program overwrite itself, but it can rename it.
        var old = exe + OldSuffix;
        try
        {
            TryDelete(old);
            File.Move(exe, old);
            try { File.Move(temp, exe); }
            catch { File.Move(old, exe); throw; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(temp);
            throw new UpdateException("I could not replace my file. Close other copies of Cowboy Cooling and try again, or download the new version.", ex);
        }
        Log.Info($"Update to {release.Version} installed; starting the new copy");
        try { Process.Start(start); }
        catch (System.ComponentModel.Win32Exception ex)
        {
            // The new version is in place, so nothing is damaged. Only the start failed (for example antivirus holds the file).
            throw new UpdateException("The new version is installed, but Windows did not let me start it. Close Cowboy Cooling and start it again.", ex) { Installed = true };
        }
    }

    private static async Task DownloadAsync(string temp, ProgramRelease release, IProgress<double>? progress)
    {
        if (Network.WhyOffline is { } why) throw new UpdateException(why);
        // One time limit for the full download: the HttpClient time limit stops only at the headers.
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(15));
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("CowboyCooling/" + Current);
        using var response = await http.GetAsync(Relay.BaseUrl + "/cc/download", HttpCompletionOption.ResponseHeadersRead, limit.Token);
        if (!response.IsSuccessStatusCode)
            throw new UpdateException("The relay has no download for this version yet. Try again later, or use the download page.");
        var total = response.Content.Headers.ContentLength ?? release.Size;
        await using (var input = await response.Content.ReadAsStreamAsync(limit.Token))
        await using (var output = File.Create(temp))
        using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, limit.Token)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), limit.Token);
                sha.AppendData(buffer, 0, read);
                done += read;
                if (total is > 0) progress?.Report(Math.Min(1.0, done / (double)total.Value));
            }
            if (Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant() != release.Sha256)
            {
                output.Close();
                TryDelete(temp);
                throw new UpdateException("The download did not pass my check (wrong checksum). I deleted it and changed nothing.");
            }
        }
    }

    private static bool CanWrite(string dir)
    {
        try
        {
            using (File.Create(Path.Combine(dir, ".cowboy-write-test"), 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// In the new copy after an update: closes the old copy (it runs from the renamed .old file; ground rule 14),
    /// then removes the files that the update itself made.
    /// </summary>
    public static void CleanUpAfterUpdate()
    {
        if (Environment.ProcessPath is not { } exe) return;
        _ = Task.Run(async () =>
        {
            CloseOldCopy(exe + OldSuffix);
            for (var i = 0; i < 10 && (File.Exists(exe + OldSuffix) || File.Exists(exe + TempSuffix)); i++)
            {
                TryDelete(exe + OldSuffix);
                TryDelete(exe + TempSuffix);
                await Task.Delay(1000);
            }
        });
    }

    private static void CloseOldCopy(string oldExe)
    {
        var me = Environment.ProcessId;
        // A renamed program keeps its process name, so the old copy has the same name as this one.
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Environment.ProcessPath!)))
        {
            using (p)
            {
                try
                {
                    if (p.Id == me || !string.Equals(p.MainModule?.FileName, oldExe, StringComparison.OrdinalIgnoreCase)) continue;
                    Log.Info("Closing the old version after the update");
                    p.CloseMainWindow();
                    // Give it time: it gives the fans back to the BIOS before it closes. Kill only as the last step.
                    if (!p.WaitForExit(20000)) p.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    Log.Warn("Could not close the old version: " + ex.Message);
                }
            }
        }
    }
}

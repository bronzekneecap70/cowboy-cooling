using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace CowboyCooling.App.Services;

/// <summary>
/// Gets the official PawnIO setup for the user (owner ask 2026-12-01: no web page detour).
/// Only after the user clicks "Install PawnIO" and only while Online. The file comes from the PawnIO GitHub
/// release, must carry a valid Windows signature from the PawnIO maker, and is then started normally: the
/// PawnIO setup asks Windows for admin rights itself, and the user clicks through it. Cowboy Cooling never
/// installs the driver silently and sends nothing but the download request.
/// </summary>
public static class PawnIoSetup
{
    public const string DownloadUrl = "https://github.com/namazso/PawnIO.Setup/releases/latest/download/PawnIO_setup.exe";
    public const string Page = "https://pawnio.eu/";

    /// <summary>The signer of the PawnIO setup (organization field of its code-signing certificate).</summary>
    private const string Signer = "O=namazso";

    /// <summary>Downloads, checks and starts the setup. Returns null when the setup started, or the reason it did not.</summary>
    public static async Task<string?> RunAsync()
    {
        var folder = Path.Combine(Path.GetTempPath(), "CowboyCooling");
        var file = Path.Combine(folder, "PawnIO_setup.exe");
        try
        {
            Directory.CreateDirectory(folder);
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("CowboyCooling");
                var bytes = await http.GetByteArrayAsync(DownloadUrl);
                if (bytes.Length < 100_000 || bytes.Length > 50_000_000)
                    return "The download did not look like the PawnIO setup.";
                await File.WriteAllBytesAsync(file, bytes);
            }

            if (!IsSignedByPawnIo(file, out var why))
            {
                TryDelete(file);
                Log.Warn("PawnIO setup refused: " + why);
                return "The downloaded file does not carry the PawnIO signature, so I deleted it. " + why;
            }

            Log.Info("PawnIO setup downloaded and signature OK; starting it");
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            return null;
        }
        catch (HttpRequestException ex) { Log.Warn("PawnIO download failed: " + ex.Message); return "The download failed: " + ex.Message; }
        catch (TaskCanceledException) { Log.Warn("PawnIO download timed out"); return "The download took too long. Try again later."; }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return "The Windows admin prompt was closed, so PawnIO was not installed."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Log.Warn("PawnIO setup failed: " + ex.Message);
            return "I could not start the setup: " + ex.Message;
        }
    }

    /// <summary>True when Windows trusts the file's signature and the signer is the PawnIO maker.</summary>
    private static bool IsSignedByPawnIo(string file, out string why)
    {
        var trust = WinTrust.Verify(file);
        if (trust != 0) { why = $"Windows does not trust the signature (code 0x{trust:X8})."; return false; }
        try
        {
#pragma warning disable SYSLIB0057 // reads the signer of a signed file; no other API in .NET 8 does this
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
#pragma warning restore SYSLIB0057
            if (cert.Subject.Contains(Signer, StringComparison.OrdinalIgnoreCase)) { why = ""; return true; }
            why = "The signer is not the PawnIO maker.";
            return false;
        }
        catch (System.Security.Cryptography.CryptographicException) { why = "The file has no signature."; return false; }
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>WinVerifyTrust: the same signature check Windows does before it runs a downloaded file.</summary>
    private static class WinTrust
    {
        private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileInfo
        {
            public uint cbStruct;
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Data
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;          // 2 = no UI
            public uint fdwRevocationChecks; // 0 = none
            public uint dwUnionChoice;       // 1 = file
            public IntPtr pFile;
            public uint dwStateAction;       // 1 = verify, 2 = close
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
            public IntPtr pSignatureSettings;
        }

        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
        private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid action, ref Data data);

        public static int Verify(string path)
        {
            var info = new FileInfo { cbStruct = (uint)Marshal.SizeOf<FileInfo>(), pcwszFilePath = path };
            var pInfo = Marshal.AllocHGlobal(Marshal.SizeOf<FileInfo>());
            try
            {
                Marshal.StructureToPtr(info, pInfo, false);
                var data = new Data
                {
                    cbStruct = (uint)Marshal.SizeOf<Data>(),
                    dwUIChoice = 2,
                    dwUnionChoice = 1,
                    pFile = pInfo,
                    dwStateAction = 1,
                };
                var result = WinVerifyTrust(new IntPtr(-1), GenericVerifyV2, ref data);
                data.dwStateAction = 2;
                WinVerifyTrust(new IntPtr(-1), GenericVerifyV2, ref data);
                return result;
            }
            finally
            {
                Marshal.DestroyStructure<FileInfo>(pInfo);
                Marshal.FreeHGlobal(pInfo);
            }
        }
    }
}

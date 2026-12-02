using System.Windows;
using System.Windows.Threading;
using CowboyCooling.App.Services;

namespace CowboyCooling.App;

public partial class App : Application
{
    private bool _showing;
    private static Mutex? _single;
    private static bool _otherIsAdmin;
    private const string ShowSignal = @"Local\CowboyCooling.Show";

    public App()
    {
        if (!FirstCopy())
        {
            // A copy already runs (maybe hidden in the tray). Show that copy and stop this one:
            // two copies would write the same files and could set the fans against each other.
            try { using var show = EventWaitHandle.OpenExisting(ShowSignal); show.Set(); }
            catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException or System.IO.IOException) { }
            if (_otherIsAdmin)
                MessageBox.Show("Cowboy Cooling already runs with admin rights. Open it from the tray icon (near the clock).", "Cowboy Cooling");
            Environment.Exit(0);
        }
        DispatcherUnhandledException += OnUiError;
        Theme.HookTitleBars();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrashLog(e.ExceptionObject as Exception);
    }

    /// <summary>
    /// True when no other copy runs. After an update or a restart with admin rights the old copy is still closing,
    /// so this copy waits for it a little. Test runs (pictures, --no-admin) skip the check.
    /// </summary>
    private static bool FirstCopy()
    {
        var args = Environment.GetCommandLineArgs();
        bool Has(string a) => args.Any(x => x.StartsWith(a, StringComparison.OrdinalIgnoreCase));
        if (Has("--layout-shots") || Has("--no-admin")) return true;
        try
        {
            _single = new Mutex(false, @"Local\CowboyCooling.Single");
            var wait = Has("--updated") || Has("--restarted") ? TimeSpan.FromSeconds(30) : TimeSpan.FromSeconds(3);
            // After an update or restart the old copy must close by itself; if it hangs, this copy goes on (and closes it).
            if (!_single.WaitOne(wait) && !Has("--updated") && !Has("--restarted")) return false;
        }
        catch (AbandonedMutexException) { /* the old copy ended without letting go: we have it now */ }
        catch (UnauthorizedAccessException)
        {
            // A copy with admin rights holds it. During an update or restart that copy is the old one, which is closing.
            if (Has("--updated") || Has("--restarted")) return true;
            _otherIsAdmin = true;
            return false;
        }
        catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or System.IO.IOException) { return true; }
        EventWaitHandle show;
        try { show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignal); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException) { return true; }
        new Thread(() =>
        {
            while (show.WaitOne())
                Current?.Dispatcher.BeginInvoke(() =>
                {
                    try { if (Current.MainWindow is { IsLoaded: true } w) Tray.Open(w); }
                    catch (InvalidOperationException) { /* the window is closing */ }
                });
        }) { IsBackground = true, Name = "Show signal" }.Start();
        return true;
    }

    /// <summary>An error in the window: write crash.log, tell the user, and keep the program open.</summary>
    private void OnUiError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var path = WriteCrashLog(e.Exception);
        e.Handled = true;
        if (_showing) return; // one pop-up at a time
        _showing = true;
        try
        {
            MessageDialog.Show(MainWindow is { IsLoaded: true } w ? w : null, "Something went wrong",
                "I kept the program open, partner.\n\n" + e.Exception.Message +
                (path is null ? "" : "\n\nThe details are in the log:\n" + Log.Clean(path) + "\n\nPlease send it with Report a Bug (gear > Report and Request)."));
        }
        catch (Exception) { /* the pop-up itself failed: the log is written */ }
        finally { _showing = false; }
    }

    /// <summary>Writes the error to the log and returns the log folder.</summary>
    public static string? WriteCrashLog(Exception? ex)
    {
        if (ex is null) return null;
        Log.Error("Unhandled error", ex);
        return Log.Folder;
    }
}

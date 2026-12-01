using System.Windows;
using System.Windows.Threading;
using CowboyCooling.App.Services;

namespace CowboyCooling.App;

public partial class App : Application
{
    private bool _showing;

    public App()
    {
        DispatcherUnhandledException += OnUiError;
        Theme.HookTitleBars();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrashLog(e.ExceptionObject as Exception);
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

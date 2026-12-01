using System.IO;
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
                (path is null ? "" : "\n\nThe details are in this file:\n" + path + "\n\nPlease send it with Report a bug (gear > Report and request)."));
        }
        catch (Exception) { /* the pop-up itself failed: the log is written */ }
        finally { _showing = false; }
    }

    /// <summary>Writes the error to crash.log in the program's own data folder. No names or hardware data are added.</summary>
    public static string? WriteCrashLog(Exception? ex)
    {
        if (ex is null) return null;
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            var path = Path.Combine(AppData.Folder, "crash.log");
            var v = typeof(App).Assembly.GetName().Version;
            File.AppendAllText(path, $"--- {DateTime.Now:yyyy-MM-dd HH:mm:ss}  version {v}\n{ex}\n\n");
            return path;
        }
        catch (Exception io) when (io is IOException or UnauthorizedAccessException) { return null; }
    }
}

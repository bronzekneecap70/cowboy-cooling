using System.IO;
using System.Windows;
using CowboyCooling.Core.Alerts;
using Forms = System.Windows.Forms;

namespace CowboyCooling.App;

/// <summary>The tray icon: shows the hottest part in its tooltip, and a Windows notice at Danger.</summary>
public sealed class Tray : IDisposable
{
    private readonly Forms.NotifyIcon _icon = new();

    public Tray(Window window)
    {
        var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
        if (info is not null)
            using (var s = info.Stream) _icon.Icon = new System.Drawing.Icon(s);
        _icon.Text = "Cowboy Cooling";
        _icon.Visible = true;
        _icon.DoubleClick += (_, _) => Open(window);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Cowboy Cooling", null, (_, _) => Open(window));
        menu.Items.Add("Exit", null, (_, _) => window.Close());
        _icon.ContextMenuStrip = menu;
    }

    private static void Open(Window window)
    {
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    public void Update(AlertLevel level, string text) => _icon.Text = text.Length > 63 ? text[..63] : text;

    public void Notice(string title, string text) => _icon.ShowBalloonTip(8000, title, text, Forms.ToolTipIcon.Warning);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}

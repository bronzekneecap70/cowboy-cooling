using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Input;
using CowboyCooling.App.Services;

namespace CowboyCooling.App;

public enum ReportKind { Bug, Feature }

/// <summary>
/// "Report a Bug" and "Request a Feature". Send goes through the relay (only after a click, only when Online).
/// Copy text puts the report on the clipboard and sends nothing.
/// A bug report can add the program version, the Windows version and (ticked, shown first) the last log lines.
/// </summary>
public partial class ReportDialog : Window
{
    private readonly ReportKind _kind;

    public ReportDialog(Window owner, ReportKind kind)
    {
        InitializeComponent();
        Owner = owner;
        _kind = kind;
        if (kind == ReportKind.Bug)
        {
            TitleText.Text = "Report a Bug";
            IntroText.Text = "Tell Deputy what went wrong. Short is fine.";
            Label1.Text = "Short title (for example: \"CPU card shows no temperature\")";
            Label2.Text = "What happened, and what did you expect?";
        }
        else
        {
            TitleText.Text = "Request a Feature";
            IntroText.Text = "Tell Deputy what would make Cowboy Cooling better.";
            Label1.Text = "Short title (for example: \"Show fan speed on the Dashboard\")";
            Label2.Text = "What should it do, and why would it help you?";
            StepsPanel.Visibility = Visibility.Collapsed;
        }
        Loaded += (_, _) => Box1.Focus();
    }

    /// <summary>The report as plain text (also used by the later Send step).</summary>
    public string BuildText()
    {
        var sb = new StringBuilder();
        sb.AppendLine(_kind == ReportKind.Bug ? "Bug report: " + Box1.Text.Trim() : "Feature request: " + Box1.Text.Trim());
        sb.AppendLine();
        sb.AppendLine(Box2.Text.Trim());
        if (_kind == ReportKind.Bug)
        {
            if (Box3.Text.Trim().Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Steps:");
                sb.AppendLine(Box3.Text.Trim());
            }
            if (AddVersion.IsChecked == true)
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                sb.AppendLine();
                sb.AppendLine($"Cowboy Cooling {v?.Major}.{v?.Minor}.{v?.Build}, Windows {Environment.OSVersion.Version}");
            }
            if (AddLog.IsChecked == true && LogPreview.Text.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Log:");
                sb.AppendLine(LogPreview.Text);
            }
        }
        return sb.ToString();
    }

    /// <summary>The log text is shown before it can be sent. At most 2,500 characters, the newest lines.</summary>
    private void OnLogTick(object sender, RoutedEventArgs e)
    {
        var on = AddLog.IsChecked == true;
        if (on)
        {
            var text = Log.LastLines(40);
            if (text.Length > 2500) text = text[^2500..];
            LogPreview.Text = text.Length > 0 ? text : "(The log is empty.)";
        }
        LogPreview.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool Filled()
    {
        if (Box1.Text.Trim().Length >= 3 && Box2.Text.Trim().Length >= 10) return true;
        ErrorText.Text = "Please write a title (3 letters or more) and a description (10 letters or more).";
        ErrorText.Visibility = Visibility.Visible;
        return false;
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        if (!Filled()) return;
        if (!Network.Check(this, "send your report")) return;
        SendButton.IsEnabled = false;
        _sending = true;
        try
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            await Relay.PostAsync(_kind == ReportKind.Bug ? "/cc/report" : "/cc/idea", new
            {
                title = Box1.Text.Trim(),
                text = BuildText(),
                version = $"{v?.Major}.{v?.Minor}.{v?.Build}",
            });
            if (!IsVisible) return; // closed while it was sent (for example Alt+F4)
            MessageDialog.Show(this, "Sent", "Thank you, partner. Your report arrived in the private inbox.");
            DialogResult = true;
        }
        catch (RelayException ex)
        {
            ErrorText.Text = ex.Message + " You can also use Copy text.";
            ErrorText.Visibility = Visibility.Visible;
            SendButton.IsEnabled = true;
        }
        finally { _sending = false; }
    }

    /// <summary>True while the report is on its way: the window stays open until the relay answers.</summary>
    private bool _sending;

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (!Filled()) return;
        try
        {
            Clipboard.SetText(BuildText());
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            ErrorText.Text = "Windows did not let Deputy use the clipboard. Please try again.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        MessageDialog.Show(this, "Copied", "Your report is on the clipboard. Nothing was sent.");
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        if (!_sending) DialogResult = false;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_sending) DialogResult = false;
    }
}

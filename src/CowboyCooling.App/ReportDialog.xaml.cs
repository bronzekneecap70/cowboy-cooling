using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace CowboyCooling.App;

public enum ReportKind { Bug, Feature }

/// <summary>
/// "Report a bug" and "Request a feature". For now the text goes only to the clipboard: nothing is sent.
/// A bug report can add the program version and the Windows version, and nothing else.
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
            TitleText.Text = "Report a bug";
            IntroText.Text = "Tell Deputy what went wrong. Short is fine.";
            Label1.Text = "Short title (for example: \"CPU card shows no temperature\")";
            Label2.Text = "What happened, and what did you expect?";
        }
        else
        {
            TitleText.Text = "Request a feature";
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
        }
        return sb.ToString();
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (Box1.Text.Trim().Length == 0 || Box2.Text.Trim().Length == 0)
        {
            ErrorText.Text = "Please fill in the title and the description.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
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

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) DialogResult = false;
    }
}

using System.Windows;

namespace CowboyCooling.App;

public partial class MessageDialog : Window
{
    private MessageDialog() => InitializeComponent();

    /// <summary>An OK pop-up.</summary>
    public static void Show(Window? owner, string title, string body)
    {
        var d = Create(owner, title, body);
        d.OkButton.IsCancel = true;
        d.ShowDialog();
    }

    /// <summary>A question with two buttons. Returns true for the first (yes) button.</summary>
    public static bool Ask(Window? owner, string title, string body, string yes, string no)
    {
        var d = Create(owner, title, body);
        d.OkButton.Content = yes;
        d.NoButton.Content = no;
        d.NoButton.Visibility = Visibility.Visible;
        return d.ShowDialog() == true;
    }

    /// <summary>A question with several buttons, in the given order. Returns the index of the button, or -1 (Esc or closed).</summary>
    public static int Choose(Window? owner, string title, string body, params string[] buttons)
    {
        var d = Create(owner, title, body);
        d.Buttons.Children.Clear();
        var result = -1;
        for (var i = 0; i < buttons.Length; i++)
        {
            var index = i;
            var b = new System.Windows.Controls.Button
            {
                Content = buttons[i],
                Style = (Style)d.FindResource(i == 0 ? "MainButton" : "GhostButton"),
                MinWidth = 80,
                Margin = new Thickness(0, 0, 8, 8),
                IsDefault = i == 0,
                IsCancel = i == buttons.Length - 1,
            };
            b.Click += (_, _) => { result = index; d.DialogResult = true; };
            d.Buttons.Children.Add(b);
        }
        d.Buttons.HorizontalAlignment = HorizontalAlignment.Left;
        d.ShowDialog();
        return result;
    }

    /// <summary>A question that the user can only answer with Yes after ticking a check box (for risky actions).</summary>
    public static bool AskWithCheck(Window? owner, string title, string body, string check, string yes, string no)
    {
        var d = Create(owner, title, body);
        var box = new System.Windows.Controls.CheckBox { Content = check, Margin = new Thickness(0, 14, 0, 0), Foreground = (System.Windows.Media.Brush)d.FindResource("TextBrush") };
        ((System.Windows.Controls.Panel)d.BodyText.Parent).Children.Insert(((System.Windows.Controls.Panel)d.BodyText.Parent).Children.IndexOf(d.BodyText) + 1, box);
        d.OkButton.Content = yes;
        d.OkButton.IsEnabled = false;
        d.OkButton.IsDefault = false;
        box.Checked += (_, _) => d.OkButton.IsEnabled = true;
        box.Unchecked += (_, _) => d.OkButton.IsEnabled = false;
        d.NoButton.Content = no;
        d.NoButton.Visibility = Visibility.Visible;
        return d.ShowDialog() == true;
    }

    /// <summary>
    /// A question that does not lock the main window: the user can still move, resize and use it.
    /// The answer comes later (true = first button). Closing the pop-up counts as the second button.
    /// </summary>
    public static void AskLater(Window? owner, string title, string body, string yes, string no, Action<bool> answered)
    {
        var d = Create(owner, title, body);
        d.OkButton.Content = yes;
        d.NoButton.Content = no;
        d.NoButton.Visibility = Visibility.Visible;
        d._modeless = true;
        d.Closed += (_, _) => answered(d._answer);
        d.Show();
    }

    /// <summary>An OK pop-up that does not lock the main window (for pop-ups at start, ground rule 11).</summary>
    public static Window ShowLater(Window? owner, string title, string body)
    {
        var d = Create(owner, title, body);
        d._modeless = true;
        d.Show();
        return d;
    }

    private bool _modeless, _answer;

    private static MessageDialog Create(Window? owner, string title, string body)
    {
        var d = new MessageDialog();
        if (owner is { IsLoaded: true }) d.Owner = owner; else d.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        d.TitleText.Text = title;
        d.BodyText.Text = body;
        return d;
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (_modeless) { _answer = true; Close(); } else DialogResult = true;
    }

    private void OnNo(object sender, RoutedEventArgs e)
    {
        if (_modeless) Close(); else DialogResult = false;
    }
}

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

    private static MessageDialog Create(Window? owner, string title, string body)
    {
        var d = new MessageDialog();
        if (owner is { IsLoaded: true }) d.Owner = owner; else d.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        d.TitleText.Text = title;
        d.BodyText.Text = body;
        return d;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnNo(object sender, RoutedEventArgs e) => DialogResult = false;
}

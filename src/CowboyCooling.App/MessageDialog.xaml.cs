using System.Windows;

namespace CowboyCooling.App;

public partial class MessageDialog : Window
{
    private MessageDialog() => InitializeComponent();

    public static void Show(Window owner, string title, string body)
    {
        var d = new MessageDialog { Owner = owner };
        d.TitleText.Text = title;
        d.BodyText.Text = body;
        d.ShowDialog();
    }

    private void OnOk(object sender, RoutedEventArgs e) => Close();
}

using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using CowboyCooling.Core;

namespace CowboyCooling.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Version {v?.Major}.{v?.Minor}.{v?.Build} (not released)";
        BuildNav();
    }

    private void BuildNav()
    {
        var first = true;
        foreach (var page in Pages.All)
        {
            var label = new StackPanel();
            label.Children.Add(new TextBlock { Text = page.Name, FontSize = 15, FontWeight = FontWeights.SemiBold });
            label.Children.Add(new TextBlock { Text = page.Western, FontSize = 11, Foreground = (System.Windows.Media.Brush)FindResource("SandBrush"), FontFamily = (System.Windows.Media.FontFamily)FindResource("TitleFont") });
            var button = new RadioButton { Content = label, GroupName = "Nav", Style = (Style)FindResource("NavButton"), ToolTip = page.Tip };
            var p = page;
            button.Checked += (_, _) => ShowPage(p, sayHello: !first);
            Nav.Children.Add(button);
            if (first) { button.IsChecked = true; first = false; }
        }
    }

    private void ShowPage(Page page, bool sayHello)
    {
        PageTitle.Text = page.Name;
        PageWestern.Text = page.Western;
        SubTabs.Items.Clear();
        foreach (var sub in page.SubPages)
        {
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = sub.Name, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
            body.Children.Add(new TextBlock { Text = sub.Shows, Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"), FontSize = 14 });
            body.Children.Add(new TextBlock { Text = "Comes in a later part. This is the program frame.", FontSize = 12, Margin = new Thickness(0, 12, 0, 0), Foreground = (System.Windows.Media.Brush)FindResource("SandBrush") });
            var card = new Border { Style = (Style)FindResource("Card"), Child = body };
            SubTabs.Items.Add(new TabItem { Header = sub.Name, Content = card });
        }
        SubTabs.SelectedIndex = 0;
        if (sayHello) Corner.Say(DeputyQuotes.ForTab(page.Name));
    }

    private void OnReportBug(object sender, RoutedEventArgs e) => new ReportDialog(this, ReportKind.Bug).ShowDialog();

    private void OnRequestFeature(object sender, RoutedEventArgs e) => new ReportDialog(this, ReportKind.Feature).ShowDialog();
}

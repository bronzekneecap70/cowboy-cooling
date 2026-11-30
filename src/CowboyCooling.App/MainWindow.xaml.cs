using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.Sensors;
using ValueType = CowboyCooling.Core.Sensors.ValueType;

namespace CowboyCooling.App;

public partial class MainWindow : Window
{
    private readonly UserSettings _settings = UserSettings.Load();
    private readonly SensorService _sensors = new();
    private readonly DispatcherTimer _timer = new();
    private readonly Dictionary<string, AlertTracker> _trackers = new();
    private readonly Dictionary<string, List<double>> _history = new();
    private readonly Dictionary<string, DateTime> _lastNotice = new();
    private readonly List<(DateTime At, string Part, double TempC, AlertLevel Level)> _posters = new();
    private readonly Tray _tray;

    private IReadOnlyList<SensorReading> _readings = Array.Empty<SensorReading>();
    private List<(MainPart Part, PartLines Lines, AlertLevel Level, string Key)> _main = new();

    private AlertLevel _worst = AlertLevel.Ok;
    private Page? _page;
    private bool _reading, _started;

    public MainWindow()
    {
        InitializeComponent();
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Version {v?.Major}.{v?.Minor}.{v?.Build} (not released)";
        _tray = new Tray(this);
        BuildNav();
        RefreshNetworkButton();
        Network.Changed += RefreshNetworkButton;
        TempData.Changed += () => Dispatcher.BeginInvoke(Evaluate);
        _timer.Tick += async (_, _) => await TickAsync();
        Loaded += async (_, _) => await StartAsync();
        Closed += (_, _) => { _timer.Stop(); _tray.Dispose(); _sensors.Dispose(); };
    }

    // ---------- Start and sensor ticks ----------

    private async Task StartAsync()
    {
        SetStatus(AlertLevel.Ok, "Starting the sensors...");
        try
        {
            await Task.Run(_sensors.Open);
        }
        catch (Exception ex)
        {
            SetStatus(AlertLevel.Warm, "I could not start the sensors: " + ex.Message);
            return;
        }
        _started = true;
        _timer.Interval = TimeSpan.FromSeconds(_settings.UpdateSeconds);
        _timer.Start();
        await TickAsync();
        AskForAdminOnce();
        if (Network.CanUse) _ = TempData.UpdateAsync();
    }

    private async Task TickAsync()
    {
        if (_reading || !_started) return;
        _reading = true;
        try
        {
            _readings = await Task.Run(_sensors.Read);
            Evaluate();
        }
        finally { _reading = false; }
    }

    /// <summary>Works out the level of every main part, updates Deputy, the tray and the visible subtab.</summary>
    private void Evaluate()
    {
        var now = DateTime.Now;
        var main = new List<(MainPart Part, PartLines Lines, AlertLevel Level, string Key)>();
        var parts = MainParts.Pick(_readings).ToList();
        foreach (var (r, kind) in MainParts.GpuExtras(_readings))
            parts.Add(new MainPart(r.SensorId, PartType.Gpu, r.PartName, kind, r.Name, r.Value, null, null));

        foreach (var p in parts)
        {
            var lines = PartLimitResolver.Resolve(TempData.General, p.Kind, p.PartName, TempData.ListFor(p.Kind), p.ReportedMaxC);
            var key = p.PartId + "|" + p.Kind;
            if (!_trackers.TryGetValue(key, out var tracker)) _trackers[key] = tracker = new AlertTracker(lines.Lines);
            else tracker.SetLines(lines.Lines);
            var level = p.TempC is { } t ? tracker.Add(t, now) : AlertLevel.Ok;
            if (p.TempC is { } temp)
            {
                if (!_history.TryGetValue(key, out var h)) _history[key] = h = new List<double>();
                h.Add(temp);
                if (h.Count > 60) h.RemoveAt(0);
            }
            main.Add((p, lines, level, key));
        }

        // New Hot or Danger events: wanted poster, Deputy speaks, Danger gives a Windows notice.
        foreach (var (p, _, level, key) in main)
        {
            var before = _main.FirstOrDefault(m => m.Key == key).Level;
            if (level > before && level >= AlertLevel.Hot && p.TempC is { } t)
            {
                _posters.Insert(0, (now, Label(p), t, level));
                Corner.Say(level == AlertLevel.Danger
                    ? $"Danger, partner! Your {Label(p).ToLowerInvariant()} is at {Temperature.Format(t, _settings.Unit)}. Close heavy programs and check the fans."
                    : $"I see trouble. Your {Label(p).ToLowerInvariant()} is hot: {Temperature.Format(t, _settings.Unit)}.");
                if (level == AlertLevel.Danger && (!_lastNotice.TryGetValue(key, out var last) || now - last > TimeSpan.FromMinutes(5)))
                {
                    _lastNotice[key] = now;
                    _tray.Notice("Danger: " + Label(p), $"{Label(p)} is at {Temperature.Format(t, _settings.Unit)}. Close heavy programs and check the fans.");
                }
            }
        }

        _main = main;
        var worst = main.Count == 0 ? AlertLevel.Ok : main.Max(m => m.Level);
        if (worst == AlertLevel.Ok && _worst >= AlertLevel.Hot) Corner.Say("All quiet in town again, partner.");
        _worst = worst;
        Corner.ShowLevel(worst);

        var hottest = main.Where(m => m.Part.TempC is not null).OrderByDescending(m => m.Part.TempC).FirstOrDefault();
        var text = hottest.Part is null
            ? "No temperature sensors found yet."
            : $"Hottest: {Label(hottest.Part)} {Temperature.Format(hottest.Part.TempC!.Value, _settings.Unit)}";
        SetStatus(worst, text);
        _tray.Update(worst, "Cowboy Cooling: " + text);
        RenderSelected();
    }

    private static string Label(MainPart p) => p.Kind switch
    {
        "cpu" => "CPU",
        "gpu" => "Graphics card",
        "gpuHotSpot" => "Graphics card hot spot",
        "gpuMemory" => "Graphics card memory",
        "nvme" => "SSD",
        "hdd" => "Hard disk",
        _ => p.PartName,
    };

    private void SetStatus(AlertLevel level, string text)
    {
        StatusTag.Content = Views.LevelTag(level);
        StatusText.Text = text;
    }

    // ---------- Admin (asked one time) ----------

    private void AskForAdminOnce()
    {
        if (SensorService.IsAdmin || _settings.AdminAsked) return;
        var cpuMissing = _main.Any(m => m.Part.Kind == "cpu" && m.Part.TempC is null) || _main.All(m => m.Part.Kind != "cpu");
        if (!cpuMissing) return;
        _settings.AdminAsked = true;
        _settings.Save();
        var yes = MessageDialog.Ask(this, "Read the CPU temperature?",
            "Windows lets programs read the CPU temperature and the motherboard sensors only with admin rights.\n\n" +
            "If you click Yes, I start again with admin rights. Windows then asks you to allow it. I only READ the sensors: " +
            "I never change fans, clocks, voltages or Windows settings.\n\n" +
            "If you click No, I show the graphics card and the drives without admin. You can ask again in Settings > About.",
            "Yes, restart with admin", "No, not now");
        if (yes) RestartAsAdmin();
    }

    public void RestartAsAdmin()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Application.Current.Shutdown();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            MessageDialog.Show(this, "Not restarted", "Windows did not allow admin rights. I keep running without them.");
        }
    }

    // ---------- Network ----------

    private void RefreshNetworkButton()
    {
        var on = Network.CanUse;
        NetDot.Fill = Views.Res(on ? "OkBrush" : "DangerBrush");
        NetText.Text = Network.Enabled ? (Network.Connected ? "Online" : "No connection") : "Offline";
        NetButton.ToolTip = on
            ? "Online: I can download the exact temperature limits for your parts, and you can send reports. I never send your hardware names. Click to go Offline."
            : Network.WhyOffline + " Offline, I use general temperature ranges (\"General estimate\").";
    }

    private async void OnNetwork(object sender, RoutedEventArgs e)
    {
        Network.SetEnabled(!Network.Enabled);
        if (!Network.Enabled) { Corner.Say("Offline it is. I use my general ranges now."); return; }
        Corner.Say("Online. I am getting the exact limits for your parts.");
        await TempData.UpdateAsync();
    }

    // ---------- Pages ----------

    private void BuildNav()
    {
        var first = true;
        foreach (var page in Pages.All)
        {
            var label = new StackPanel();
            label.Children.Add(new TextBlock { Text = page.Name, FontSize = 15, FontWeight = FontWeights.SemiBold });
            label.Children.Add(new TextBlock { Text = page.Western, FontSize = 11, Foreground = Views.Res("SandBrush"), FontFamily = (System.Windows.Media.FontFamily)FindResource("TitleFont") });
            var button = new RadioButton { Content = label, GroupName = "Nav", Style = (Style)FindResource("NavButton"), ToolTip = page.Tip };
            var p = page;
            button.Checked += (_, _) => ShowPage(p, sayHello: !first);
            Nav.Children.Add(button);
            if (first) { button.IsChecked = true; first = false; }
        }
        SubTabs.SelectionChanged += (_, e) => { if (e.Source == SubTabs) RenderSelected(); };
    }

    private void ShowPage(Page page, bool sayHello)
    {
        _page = page;
        PageTitle.Text = page.Name;
        PageWestern.Text = page.Western;
        SubTabs.Items.Clear();
        foreach (var sub in page.SubPages)
            SubTabs.Items.Add(new TabItem { Header = sub.Name, Content = new ContentControl(), Tag = sub, ToolTip = sub.Shows });
        SubTabs.SelectedIndex = 0;
        RenderSelected();
        if (sayHello) Corner.Say(DeputyQuotes.ForTab(page.Name));
    }

    private void RenderSelected()
    {
        if (_page is null || SubTabs.SelectedItem is not TabItem { Tag: SubPage sub, Content: ContentControl host }) return;
        host.Content = Build(_page.Name, sub);
    }

    private UIElement Build(string page, SubPage sub) => (page, sub.Name) switch
    {
        ("Dashboard", "Overview") => Overview(),
        ("My parts", _) => MyParts(sub.Name),
        ("All sensors", _) => AllSensors(sub.Name),
        ("Alerts", "Active now") => ActiveAlerts(),
        ("Alerts", "Past alerts") => PastAlerts(),
        ("Settings", "Warning lines") => WarningLines(),
        ("Settings", "Display") => Display(),
        ("Settings", "About") => About(),
        _ => Views.Note(sub.Shows + "\n\nComes in Part 3."),
    };

    private UIElement Waiting() => Views.Note(_started ? "No values here. Your PC may not report this, or I may need admin rights (Settings > About)." : "Starting the sensors...");

    private UIElement Overview()
    {
        if (_main.Count == 0) return Waiting();
        var wrap = new WrapPanel();
        foreach (var (p, lines, level, key) in _main)
        {
            var body = new StackPanel();
            body.Children.Add(Views.Text(Label(p), 16, "SandBrush", true));
            body.Children.Add(Views.Text(p.PartName, 12, "MutedBrush"));
            if (p.TempC is { } t)
            {
                body.Children.Add(Views.Text(Temperature.Format(t, _settings.Unit), 36, "TextBrush", true));
                var tags = new WrapPanel();
                tags.Children.Add(Views.LevelTag(level));
                tags.Children.Add(Views.SourceTag(lines.Source));
                if (p.LoadPercent is { } load)
                    tags.Children.Add(Views.Tag($"Load {load:0} %", Views.Res("InputBrush"), Views.Res("TextBrush"), "How busy the part is now. A hot part at high load is often normal; a hot part at low load is a warning sign."));
                body.Children.Add(tags);
                if (_history.TryGetValue(key, out var h)) body.Children.Add(Views.Spark(h, Views.LevelBrush(level)));
                body.Children.Add(Views.Text($"Warm {Temperature.Format(lines.Lines.Warm, _settings.Unit)} · Hot {Temperature.Format(lines.Lines.Hot, _settings.Unit)} · Danger {Temperature.Format(lines.Lines.Danger, _settings.Unit)}", 11, "MutedBrush"));
            }
            else
            {
                body.Children.Add(Views.Text("–", 36, "MutedBrush", true));
                body.Children.Add(Views.Text(p.Kind == "cpu" && !SensorService.IsAdmin
                    ? "Windows lets me read the CPU temperature only with admin rights. See Settings > About."
                    : "This part does not report a temperature.", 12, "MutedBrush"));
            }
            wrap.Children.Add(Views.Card(body, 270));
        }
        if (_main.Any(m => m.Lines.Source == LimitSource.GeneralEstimate))
        {
            var panel = new StackPanel();
            panel.Children.Add(wrap);
            panel.Children.Add(Views.Note("Some warning lines are a general estimate for that type of part. Go Online (button at the top left) to get the exact limit for your part model. I never send your hardware names: I download one list and look up your parts on this PC."));
            return panel;
        }
        return wrap;
    }

    private UIElement MyParts(string sub)
    {
        var type = sub switch
        {
            "CPU" => PartType.Cpu,
            "Graphics card" => PartType.Gpu,
            "RAM" => PartType.Memory,
            "Motherboard" => PartType.Motherboard,
            "Drives" => PartType.Storage,
            _ => (PartType?)null,
        };
        var panel = new StackPanel();
        if (type is null) // Fans: every fan sensor
        {
            var fans = _readings.Where(r => r.Type == ValueType.Fan).ToList();
            if (fans.Count == 0) return Views.Note("No fan reports its speed. Many fans are not connected to a sensor, or I need admin rights to read the motherboard (Settings > About).");
            panel.Children.Add(Views.Card(Views.SensorTable(fans, _settings.Unit)));
            return panel;
        }
        foreach (var part in _readings.Where(r => r.Part == type).GroupBy(r => r.PartId))
        {
            var body = new StackPanel();
            body.Children.Add(Views.Text(part.First().PartName, 16, "SandBrush", true));
            var rows = part.Where(r => r.Type is ValueType.Clock or ValueType.Data or ValueType.Load or ValueType.Temperature).ToList();
            body.Children.Add(rows.Count > 0 ? Views.SensorTable(rows, _settings.Unit) : Views.Text("No values reported.", 12, "MutedBrush"));
            panel.Children.Add(Views.Card(body));
        }
        if (panel.Children.Count == 0)
        {
            var names = _sensors.Parts().Where(p => p.Type == type).Select(p => p.Name).ToList();
            return names.Count == 0 ? Waiting() : Views.Note(string.Join("\n", names));
        }
        return panel;
    }

    private UIElement AllSensors(string sub)
    {
        Func<SensorReading, bool> filter = sub switch
        {
            "Temps" => r => r.Type == ValueType.Temperature,
            "Fans" => r => r.Type == ValueType.Fan,
            "Clocks" => r => r.Type == ValueType.Clock,
            "Load and power" => r => r.Type is ValueType.Load or ValueType.Power,
            _ => _ => true,
        };
        var panel = new StackPanel();
        foreach (var part in _readings.Where(filter).GroupBy(r => r.PartId))
        {
            var body = new StackPanel();
            body.Children.Add(Views.Text(part.First().PartName, 15, "SandBrush", true));
            body.Children.Add(Views.SensorTable(part, _settings.Unit));
            panel.Children.Add(Views.Card(body));
        }
        return panel.Children.Count == 0 ? Waiting() : panel;
    }

    private UIElement ActiveAlerts()
    {
        var hot = _main.Where(m => m.Level >= AlertLevel.Hot).ToList();
        if (hot.Count == 0) return Views.Note("All quiet. No part is Hot or in Danger now.");
        var wrap = new WrapPanel();
        foreach (var (p, _, level, _) in hot)
        {
            var body = new StackPanel();
            body.Children.Add(Views.LevelTag(level));
            body.Children.Add(Views.Text(Label(p), 16, "SandBrush", true));
            body.Children.Add(Views.Text(Temperature.Format(p.TempC ?? 0, _settings.Unit), 28, "TextBrush", true));
            wrap.Children.Add(Views.Card(body, 240));
        }
        return wrap;
    }

    private UIElement PastAlerts()
    {
        if (_posters.Count == 0) return Views.Note("No wanted posters yet. When a part gets Hot or goes to Danger, I put up a poster here. (Only for this session. History comes in Part 3.)");
        var wrap = new WrapPanel();
        foreach (var (at, part, t, level) in _posters.Take(50))
        {
            var body = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var title = Views.Text("WANTED", 22, "SandBrush", true);
            title.FontFamily = (System.Windows.Media.FontFamily)FindResource("TitleFont");
            title.HorizontalAlignment = HorizontalAlignment.Center;
            body.Children.Add(title);
            body.Children.Add(Views.Text(part.ToUpperInvariant(), 14, "TextBrush", true));
            body.Children.Add(Views.Text($"{Temperature.Format(t, _settings.Unit)}, last seen {at:t}", 12, "MutedBrush"));
            body.Children.Add(Views.LevelTag(level));
            var card = Views.Card(body, 200);
            card.BorderBrush = Views.Res("SandBrush");
            card.BorderThickness = new Thickness(2);
            wrap.Children.Add(card);
        }
        return wrap;
    }

    private UIElement WarningLines()
    {
        var panel = new StackPanel();
        panel.Children.Add(Views.Note("A part goes up a level only when it stays above the line for 10 seconds. It goes down again at 3 °C (5 °F) under the line. Changing the lines comes in Part 3."));
        foreach (var (kind, entry) in TempData.General.Sensors)
        {
            var current = _main.FirstOrDefault(m => m.Part.Kind == kind);
            var lines = current.Part is null ? new PartLines(entry.Lines, LimitSource.GeneralEstimate, null) : current.Lines;
            var body = new StackPanel();
            body.Children.Add(Views.Text(entry.Label, 15, "SandBrush", true));
            var tags = new WrapPanel();
            tags.Children.Add(Views.SourceTag(lines.Source));
            body.Children.Add(tags);
            body.Children.Add(Views.Text($"Warm from {Temperature.Format(lines.Lines.Warm, _settings.Unit)} · Hot from {Temperature.Format(lines.Lines.Hot, _settings.Unit)} · Danger from {Temperature.Format(lines.Lines.Danger, _settings.Unit)}"
                + (lines.MaxC is { } max ? $" · Part maximum {Temperature.Format(max, _settings.Unit)}" : ""), 13));
            panel.Children.Add(Views.Card(body));
        }
        return panel;
    }

    private UIElement Display()
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text("Temperature unit", 15, "SandBrush", true));
        var units = new WrapPanel { Margin = new Thickness(0, 6, 0, 12) };
        foreach (var (text, unit) in new[] { ("°C", TempUnit.Celsius), ("°F", TempUnit.Fahrenheit) })
        {
            var b = new Button { Content = text, Style = (Style)FindResource(_settings.Unit == unit ? "MainButton" : "GhostButton"), Margin = new Thickness(0, 0, 8, 8) };
            b.Click += (_, _) => { _settings.Unit = unit; _settings.Save(); RenderSelected(); Evaluate(); };
            units.Children.Add(b);
        }
        body.Children.Add(units);
        body.Children.Add(Views.Text("Update speed", 15, "SandBrush", true));
        var speeds = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var s in new[] { 1, 2, 5 })
        {
            var b = new Button { Content = $"Every {s} s", Style = (Style)FindResource(_settings.UpdateSeconds == s ? "MainButton" : "GhostButton"), Margin = new Thickness(0, 0, 8, 8) };
            b.Click += (_, _) => { _settings.UpdateSeconds = s; _settings.Save(); _timer.Interval = TimeSpan.FromSeconds(s); RenderSelected(); };
            speeds.Children.Add(b);
        }
        body.Children.Add(speeds);
        return Views.Card(body);
    }

    private UIElement About()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        var body = new StackPanel();
        body.Children.Add(Views.Text($"Cowboy Cooling {v?.Major}.{v?.Minor}.{v?.Build}", 16, "SandBrush", true));
        body.Children.Add(Views.Text("I only READ your sensors. I never change fans, clocks, voltages, BIOS, drivers or Windows settings. I send nothing about your PC. Online, I only download the parts list and send reports when you click Send.", 13));
        body.Children.Add(Views.Text(TempData.DownloadedAt is { } at ? $"\nParts list downloaded: {at:g}" : "\nParts list: not downloaded yet (go Online). Until then, the warning lines are a general estimate.", 13, "MutedBrush"));
        body.Children.Add(Views.Text(SensorService.IsAdmin ? "\nAdmin rights: yes (CPU and motherboard sensors can be read)." : "\nAdmin rights: no. The CPU temperature and motherboard sensors need admin rights.", 13, "MutedBrush"));
        if (!SensorService.IsAdmin)
        {
            var b = new Button { Content = "Restart with admin rights", Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
            b.Click += (_, _) =>
            {
                if (MessageDialog.Ask(this, "Restart with admin rights?", "Windows then asks you to allow it. I only READ the sensors.", "Yes, restart", "No"))
                    RestartAsAdmin();
            };
            body.Children.Add(b);
        }
        body.Children.Add(Views.Text("\nLicenses: Rye font by Sorkin Type (SIL Open Font License 1.1). LibreHardwareMonitor (Mozilla Public License 2.0).", 12, "MutedBrush"));
        return Views.Card(body);
    }

    // ---------- Reports ----------

    private void OnReportBug(object sender, RoutedEventArgs e) => new ReportDialog(this, ReportKind.Bug).ShowDialog();

    private void OnRequestFeature(object sender, RoutedEventArgs e) => new ReportDialog(this, ReportKind.Feature).ShowDialog();
}

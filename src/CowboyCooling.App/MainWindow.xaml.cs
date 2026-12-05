using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.History;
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
    private readonly TempHistory _hist = LocalStore.LoadHistory();
    private readonly List<RodeoReport> _rodeos = LocalStore.LoadRodeos();
    private readonly RodeoTracker _rodeo = new();
    private readonly RoundupBook _roundups = LocalStore.LoadRoundups();
    private readonly DispatcherTimer _gameTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMinutes(5) };
    private DateTime _lastTick = DateTime.Now;

    private IReadOnlyList<SensorReading> _readings = Array.Empty<SensorReading>();
    private List<(MainPart Part, PartLines Lines, AlertLevel Level, string Key)> _main = new();

    private AlertLevel _worst = AlertLevel.Ok;
    private WatchStrip? _strip;

    /// <summary>True when the window is taller than wide (for example on a vertical monitor).</summary>
    private bool IsTall => ActualHeight > ActualWidth && ActualWidth > 0;
    private bool _deputyRoom = true;
    private Page? _page;
    private bool _reading, _started;
    private string? _tickError;
    private static bool _toolTipOpen;

    static MainWindow()
    {
        // Tooltip events do not bubble up to the window, so watch them on every element.
        EventManager.RegisterClassHandler(typeof(FrameworkElement), ToolTipService.ToolTipOpeningEvent, new ToolTipEventHandler((_, _) => _toolTipOpen = true), true);
        EventManager.RegisterClassHandler(typeof(FrameworkElement), ToolTipService.ToolTipClosingEvent, new ToolTipEventHandler((_, _) => _toolTipOpen = false), true);
    }

    public MainWindow()
    {
        Theme.Apply(Theme.IsLight(_settings.ThemeMode));
        InitializeComponent();
        FitToScreen();
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnWindowsColors;
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Version {v?.Major}.{v?.Minor}.{v?.Build}";
        _tray = new Tray(this);
        BuildNav();
        RefreshNetworkButton();
        Network.Changed += RefreshNetworkButton;
        TempData.Changed += () => Dispatcher.BeginInvoke(Evaluate);
        _timer.Tick += async (_, _) => await TickAsync();
        Loaded += async (_, _) => await StartAsync();
        _gameTimer.Tick += async (_, _) => await CheckGameAsync();
        _saveTimer.Tick += (_, _) => { LocalStore.SaveHistory(_hist); CheckDust(); };
        UpdateDeputyColumn();
        HolidayCostume.Changed += OnHoliday;
        HolidayCostume.Start(() => _settings.HolidayCostumes);
        OnHoliday();
        Closing += (_, _) => _closing = true;
        InitFans();
        Closed += (_, _) =>
        {
            _timer.Stop(); _gameTimer.Stop(); _saveTimer.Stop();
            EndRodeo();
            LocalStore.SaveHistory(_hist);
            if (!ShotsMode) LocalStore.SaveDust(_dust);
            _stress?.Dispose();
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnWindowsColors;
            _strip?.Close();
            _tray.Dispose(); _sensors.Dispose();
        };
    }

    // ---------- Start and sensor ticks ----------

    private async Task StartAsync()
    {
        if (RelaunchWithAdminIfChosen()) return; // the copy with admin rights takes over
        SetStatus(AlertLevel.Ok, "Starting the sensors...");
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        Log.Info($"Start: Cowboy Cooling {v}, Windows {Environment.OSVersion.Version}, admin {(SensorService.IsAdmin ? "yes" : "no")}, PawnIO {(SensorService.HasPawnIo ? "yes" : "no")}, window {(int)ActualWidth}x{(int)ActualHeight}");
        try
        {
            await Task.Run(_sensors.Open);
        }
        catch (Exception ex)
        {
            Log.Error("Sensors did not start", ex);
            SetStatus(AlertLevel.Warm, "I could not start the sensors: " + ex.Message);
            return;
        }
        _started = true;
        _timer.Interval = TimeSpan.FromSeconds(_settings.UpdateSeconds);
        _timer.Start();
        _gameTimer.Start();
        _saveTimer.Start();
        await TickAsync();
        CheckRoundup();
        BadgeDay();
        if (ShotsMode) { await TakeLayoutShotsAsync(); return; }
        if (_settings.WatchStrip) ToggleStrip(true);
        WhatsNew.ShowIfNew(this, _settings, ShotsMode);
        AskForAdminOnce();
        if (Network.CanUse) _ = TempData.UpdateAsync();
        _ = StartUpdateChecksAsync();
    }

    private async Task TickAsync()
    {
        if (_reading || !_started) return;
        _reading = true;
        try
        {
            _readings = await Task.Run(_sensors.Read);
            if (_stress is null && DateTime.Now - _driveHealthAt > TimeSpan.FromMinutes(1)) // not during the stress test (a slow drive could delay it)
            {
                _driveHealthAt = DateTime.Now;
                _driveHealth = await Task.Run(_sensors.DriveHealth);
                WarnDriveHealth();
            }
            Evaluate();
            _tickError = null;
        }
        catch (Exception ex)
        {
            // A sensor or page error must not give a pop-up each second. Log it one time, show it, keep going.
            if (ex.Message != _tickError) Log.Error("Sensor tick failed", ex);
            _tickError = ex.Message;
            // Fan safety: without good readings the fan curve cannot react to heat, so the BIOS takes the fans back.
            if (_fanPlan is not null || _fanWritten.Count > 0)
            {
                StopFans(say: false);
                Corner.Say("I lost some sensors, so I gave the fans back to the BIOS, partner.");
            }
            SetStatus(AlertLevel.Warm, "I could not read some sensors. I try again.");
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
        // The PC slept: the rodeo ends at its last reading, before a new reading moves that time.
        if (_rodeo.Running && now - _rodeo.Last > RodeoTracker.MaxGap) EndRodeo();

        foreach (var p in parts)
        {
            var lines = PartLimitResolver.Resolve(TempData.General, p.Kind, p.PartName, TempData.ListFor(p.Kind), p.ReportedMaxC,
                _settings.UserLines.TryGetValue(p.Kind, out var u) ? u : null);
            var key = p.PartId + "|" + p.Kind;
            if (!_trackers.TryGetValue(key, out var tracker)) _trackers[key] = tracker = new AlertTracker(lines.Lines);
            else tracker.SetLines(lines.Lines);
            // A missing reading keeps the last level for a short time: a part in Danger does not drop to OK for one tick.
            var level = p.TempC is { } t ? tracker.Add(t, now) : tracker.LevelWithoutReading(now);
            if (p.TempC is { } temp)
            {
                if (!_history.TryGetValue(key, out var h)) _history[key] = h = new List<double>();
                h.Add(temp);
                if (h.Count > 60) h.RemoveAt(0);
            }
            main.Add((p, lines, level, key));
            if (p.TempC is { } tc)
            {
                _hist.Add(key, Label(p), tc, now);
                AddDust(p, tc, now);
                _rodeo.Add(Label(p), tc, level >= AlertLevel.Hot, now, (now - _lastTick).TotalSeconds);
            }
        }
        if (now.Date != _lastTick.Date && _lastTick != default) { CheckRoundup(); BadgeDay(); } // the program ran past midnight
        _lastTick = now;

        // New Hot or Danger events: wanted poster, Deputy speaks, Danger gives a Windows notice.
        foreach (var (p, _, level, key) in main)
        {
            var before = _main.FirstOrDefault(m => m.Key == key).Level;
            if (level > before && level >= AlertLevel.Hot && p.TempC is { } t)
            {
                _posters.Insert(0, (now, Label(p), t, level));
                _roundups.CountAlert(now, level);
                if (level == AlertLevel.Danger) { _badges.Danger(now); if (!ShotsMode) LocalStore.SaveBadges(_badges); }
                LocalStore.SaveRoundups(_roundups);
                Corner.Say(level == AlertLevel.Danger
                    ? $"Danger, partner! Your {LowerLabel(p)} is at {Temperature.Format(t, _settings.Unit)}. Close heavy programs and check the fans."
                    : $"I see trouble. Your {LowerLabel(p)} is hot: {Temperature.Format(t, _settings.Unit)}.");
                if (level == AlertLevel.Danger && (!_lastNotice.TryGetValue(key, out var last) || now - last > TimeSpan.FromMinutes(5)))
                {
                    _lastNotice[key] = now;
                    _tray.Notice("Danger: " + Label(p), $"{Label(p)} is at {Temperature.Format(t, _settings.Unit)}. Close heavy programs and check the fans.");
                    if (_settings.Sounds) Sounds.Play(Sounds.Kind.Danger);
                }
            }
        }

        _main = main;
        FeedSnapshot(now);
        var worst = main.Count == 0 ? AlertLevel.Ok : main.Max(m => m.Level);
        if (worst == AlertLevel.Ok && _worst >= AlertLevel.Hot)
        {
            Corner.Say("All quiet in town again, partner.");
            if (_settings.Sounds) Sounds.Play(Sounds.Kind.AllClear);
        }
        else if (worst == AlertLevel.Hot && _worst < AlertLevel.Hot && _settings.Sounds) Sounds.Play(Sounds.Kind.Hot);
        _worst = worst;
        Corner.ShowLevel(worst);

        var hottest = main.Where(m => m.Part.TempC is not null).OrderByDescending(m => m.Part.TempC).FirstOrDefault();
        var text = hottest.Part is null
            ? "No temperature sensors found yet."
            : $"Hottest: {Label(hottest.Part)} {Temperature.Format(hottest.Part.TempC!.Value, _settings.Unit)}";
        SetStatus(worst, text);
        _tray.Update(worst, "Cowboy Cooling: " + text);
        RenderSelected(fromTick: true);
        DriveFans();
        WatchStress();
        _strip?.Show(Groups().Select(g => new StripGroup(g.Id,
            g.Head is { } h ? new StripItem(Label(h.Part), h.Part.TempC, h.Level) : new StripItem(g.Title, null, g.Level),
            g.More.Select(e => new StripItem(Label(e.Part), e.Part.TempC, e.Level)).ToList(), g.Head is null)).ToList(), _settings.Unit);
    }

    /// <summary>Holiday costume and background on or off (from the PC clock).</summary>
    private void OnHoliday()
    {
        var h = HolidayCostume.Current;
        HolidaySky.Children.Clear();
        if (CowboyCooling.App.HolidaySky.Build(h, DateTime.Now) is { } sky) HolidaySky.Children.Add(sky);
        NormalSky.Visibility = h == Holiday.None ? Visibility.Visible : Visibility.Collapsed;
        Corner.HolidayChanged();
    }

    private void OnWindowsColors(object? sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (_settings.ThemeMode != "windows") return;
        Dispatcher.BeginInvoke(() => { Theme.Apply(Theme.WindowsUsesLight()); RenderSelected(); });
    }

    /// <summary>Opens or closes the Watch strip (a small window, always on top, with live temperatures only).</summary>
    private void ToggleStrip(bool open)
    {
        if (open && _strip is null)
        {
            _strip = new WatchStrip(_settings);
            _strip.Closed += (_, _) => { _strip = null; if (IsLoaded && !_closing) { _settings.WatchStrip = false; _settings.Save(); RenderSelected(); } };
            _strip.Show();
            Evaluate();
            if (!ShotsMode) AwardOne("night");
        }
        else if (!open) _strip?.Close();
        _settings.WatchStrip = open; _settings.Save();
    }

    private bool _closing;
    private void OnStrip(object sender, RoutedEventArgs e) { ToggleStrip(_strip is null); RenderSelected(); }

    /// <summary>The label inside a sentence: "your Graphics Card", but "your C: drive" keeps its capital letter.</summary>
    private static string LowerLabel(MainPart p) => InSentence(Label(p));

    /// <summary>A part name inside a sentence: "your CPU", "your Graphics Card", "your C: drive", but "your graphics in the CPU".</summary>
    private static string InSentence(string label) =>
        label.StartsWith("Graphics Card") || label.StartsWith("CPU") || label.Length > 1 && label[1] == ':' ? label
        : char.ToLowerInvariant(label[0]) + label[1..];

    private static string Label(MainPart p) => p.Kind switch
    {
        "cpu" => "CPU",
        "gpu" => MainParts.IsBuiltInGraphics(p.PartName) ? "Graphics in the CPU" : "Graphics Card",
        "gpuHotSpot" => "Graphics Card hot spot",
        "gpuMemory" => "Graphics Card memory",
        "nvme" or "hdd" => DriveLetters.ForPart(p.PartId) is { } letters ? letters + " drive" : p.Kind == "nvme" ? "SSD" : "Hard disk",
        _ => p.PartName,
    };

    private void SetStatus(AlertLevel level, string text)
    {
        var brush = Views.LevelBrush(level);
        StatusWord.Text = $"{Views.LevelIcon(level)} {AlertLevelText.Word(level)}";
        StatusWord.Foreground = brush;
        StatusCard.BorderBrush = brush;
        StatusText.Text = text;
        // Hot and Danger pulse softly, so the user sees them from the corner of an eye.
        StatusCard.BeginAnimation(OpacityProperty, level >= AlertLevel.Hot
            ? new System.Windows.Media.Animation.DoubleAnimation(1, 0.6, TimeSpan.FromMilliseconds(700)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }
            : null);
    }

    // ---------- Rodeo mode ----------

    private async Task CheckGameAsync()
    {
        if (ComingSoon.On || !_settings.RodeoMode) { EndRodeo(); return; }
        var current = _rodeo.Path;
        var game = await Task.Run(() => GameWatcher.FindGame(current));
        // The PC slept, or the player switched to another game: the old session ends first.
        if (_rodeo.Running && (DateTime.Now - _rodeo.Last > RodeoTracker.MaxGap
                || game is not null && !string.Equals(game, _rodeo.Path, StringComparison.OrdinalIgnoreCase)))
            EndRodeo();
        if (game is not null && !_rodeo.Running)
        {
            _rodeo.Begin(RodeoTracker.GameName(game), DateTime.Now, game);
            Corner.Say("Rodeo time! I watch the temps while you play.");
            Log.Info("Rodeo start");
        }
        else if (game is null && _rodeo.Running)
        {
            EndRodeo();
        }
    }

    private void EndRodeo()
    {
        // After a long gap (sleep) the session ends at its last reading, not now.
        var end = _rodeo.Running && DateTime.Now - _rodeo.Last > RodeoTracker.MaxGap ? _rodeo.Last : DateTime.Now;
        if (_rodeo.End(end) is not { } report) return;
        _rodeos.Insert(0, report);
        LocalStore.SaveRodeos(_rodeos);
        var hottest = report.Parts.OrderByDescending(p => p.MaxC).First();
        Corner.Say($"Good ride, partner. The hottest part was the {InSentence(hottest.Label)} at {Temperature.Format(hottest.MaxC, _settings.Unit)}.");
        Award(_badges.AfterRodeo(report, DateTime.Now));
        RenderSelected();
    }

    // ---------- Admin (asked one time) ----------

    private void AskForAdminOnce()
    {
        if (SensorService.IsAdmin || _settings.AdminAsked || ShotsMode || !SensorService.HasPawnIo) return;
        var cpuMissing = _main.Any(m => m.Part.Kind == "cpu" && m.Part.TempC is null) || _main.All(m => m.Part.Kind != "cpu");
        if (!cpuMissing) return;
        _settings.AdminAsked = true;
        _settings.Save();
        MessageDialog.AskLater(this, "Read the CPU temperature?",
            "Windows lets programs read the CPU temperature only with admin rights. Restart with admin rights?\n\n" +
            "With admin rights I only read more sensors. You can also do this later in Settings > About.",
            "Yes, restart with admin", "Not now", yes => { if (yes) RestartAsAdmin(); });
    }

    /// <summary>PawnIO at the start of the program. The sensors find a PawnIO installed later only after a restart.</summary>
    private readonly bool _pawnIoAtStart = SensorService.HasPawnIo;

    /// <summary>Restarts with admin rights and remembers the choice (owner 2026-12-01), so later starts ask Windows for them too.</summary>
    public void RestartAsAdmin()
    {
        _settings.StartWithAdmin = true;
        _settings.Save();
        if (StartElevated()) { PrepareProgramExit(); Application.Current.Shutdown(); return; }
        _settings.StartWithAdmin = false;
        _settings.Save();
        MessageDialog.Show(this, "Not restarted", "Windows did not allow admin rights. I keep running without them.");
    }

    /// <summary>Starts a new copy with admin rights (Windows shows its prompt). False when the user or Windows said no.</summary>
    private static bool StartElevated()
    {
        try
        {
            // Pass the arguments on (for example "--updated", so the new copy still cleans up after an update).
            var args = string.Join(" ", Environment.GetCommandLineArgs().Skip(1)
                .Where(a => !a.Equals("--restarted", StringComparison.OrdinalIgnoreCase)).Append("--restarted").Select(a => "\"" + a + "\""));
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, args) { UseShellExecute = true, Verb = "runas" });
            Log.Info("Restart with admin rights");
            return true;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log.Info("Admin rights not given: " + ex.NativeErrorCode);
            return false;
        }
    }

    /// <summary>
    /// At start: if the user chose admin rights before, ask Windows for them again. If Windows says no,
    /// this copy keeps running without them (the choice stays; it can be turned off in Settings > About).
    /// </summary>
    private bool RelaunchWithAdminIfChosen()
    {
        // "--no-admin": test runs while the owner is away never show a Windows admin prompt (ground rule 17).
        var noAdmin = Environment.GetCommandLineArgs().Any(a => a.Equals("--no-admin", StringComparison.OrdinalIgnoreCase));
        if (!_settings.StartWithAdmin || SensorService.IsAdmin || ShotsMode || noAdmin) return false;
        if (!StartElevated()) return false;
        Application.Current.Shutdown();
        return true;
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
        Log.Info("Network: " + (Network.Enabled ? "Online" : "Offline"));
        if (!Network.Enabled) { Corner.Say("Offline it is. I use my general ranges now."); return; }
        Corner.Say("Online. I am getting the exact limits for your parts.");
        await TempData.UpdateAsync();
    }

    // ---------- Layout: windowed, full screen and tall (vertical monitor) ----------

    private bool? _tallLayout;
    private readonly Dictionary<FrameworkElement, Thickness> _sidebarMargins = new();

    /// <summary>The window always fits the screen. On a vertical monitor it starts tall and uses most of the height.</summary>
    /// <summary>Starts centered on the PRIMARY monitor (SystemParameters.WorkArea is the primary monitor's free area).</summary>
    private void FitToScreen()
    {
        var area = SystemParameters.WorkArea;
        if (area.Height > area.Width)
        {
            Width = Math.Max(MinWidth, area.Width * 0.96);
            Height = Math.Max(MinHeight, area.Height * 0.9);
        }
        else
        {
            if (Width > area.Width) Width = Math.Max(MinWidth, area.Width * 0.96);
            if (Height > area.Height) Height = Math.Max(MinHeight, area.Height * 0.92);
        }
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + (area.Height - Height) / 2;
    }

    private void Root_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var tall = e.NewSize.Height > e.NewSize.Width;
        if (tall == _tallLayout) return;
        _tallLayout = tall;
        Log.Info("Layout: " + (tall ? "tall" : "wide"));
        UseTallLayout(tall);
    }

    /// <summary>Tall window: the sidebar becomes a top bar (its parts side by side, they wrap). Wide window: the normal sidebar.</summary>
    private void UseTallLayout(bool tall)
    {
        // Tall: name block and Watch strip on the first line, the tabs under them.
        FrameworkElement[] parts = { LogoBlock, StatusCard, SidebarFooter, NavScroll };
        if (_sidebarMargins.Count == 0)
            foreach (var p in parts) _sidebarMargins[p] = p.Margin;
        SidebarDock.Children.Clear();
        SidebarWrap.Children.Clear();
        foreach (var p in parts)
        {
            p.Margin = tall ? new Thickness(0, 0, 28, 8) : _sidebarMargins[p];
            if (tall) { SidebarWrap.Children.Add(p); if (p == SidebarFooter) p.VerticalAlignment = VerticalAlignment.Bottom; }
            else
            {
                DockPanel.SetDock(p, p == SidebarFooter ? Dock.Bottom : Dock.Top);
                if (p != NavScroll) SidebarDock.Children.Add(p);
            }
        }
        if (!tall) SidebarDock.Children.Add(NavScroll); // last child fills the space
        SidebarWrap.Visibility = tall ? Visibility.Visible : Visibility.Collapsed;
        SidebarDock.Visibility = tall ? Visibility.Collapsed : Visibility.Visible;
        Nav.Orientation = tall ? Orientation.Horizontal : Orientation.Vertical;
        Nav.ItemWidth = tall ? double.NaN : 232;
        NavScroll.VerticalScrollBarVisibility = tall ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        LogoBlock.Width = tall ? 268 : double.NaN;
        StatusCard.Width = tall ? 260 : double.NaN;
        VersionText.Visibility = tall ? Visibility.Collapsed : Visibility.Visible; // the top bar stays short

        Grid.SetRowSpan(SidebarBorder, tall ? 1 : 2);
        Grid.SetColumnSpan(SidebarBorder, tall ? 2 : 1);
        SidebarBorder.BorderThickness = tall ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 1, 0);
        Grid.SetRow(MainGrid, tall ? 1 : 0);
        Grid.SetRowSpan(MainGrid, tall ? 1 : 2);
        Grid.SetColumn(MainGrid, tall ? 0 : 1);
        Grid.SetColumnSpan(MainGrid, tall ? 2 : 1);
        RenderSelected();
    }

    /// <summary>On a narrow page area Deputy steps out, so the content and buttons keep their space.</summary>
    private void Main_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var scale = MascotScale(e.NewSize.Height);
        var room = e.NewSize.Width >= ColumnWidth(scale) + 580;
        if (room == _deputyRoom && scale == _mascotScale && e.PreviousSize.Width > 0) return;
        _deputyRoom = room;
        _mascotScale = scale;
        Corner.SetScale(scale);
        UpdateDeputyColumn();
    }

    private int _mascotScale = 4;

    /// <summary>
    /// Family ground rule 16: the mascot's full body is about a quarter of the page height, between 180 and 300 px,
    /// at the largest whole pixel scale that fits (crisp pixels). Deputy is 50 pixels tall: scale 4, 5 or 6.
    /// </summary>
    private static int MascotScale(double pageHeight)
    {
        var target = Math.Clamp(pageHeight / 4, 180, 300);
        return Math.Clamp((int)(target / Controls.DeputyCorner.SpriteHeight), 4, 6);
    }

    /// <summary>Deputy (36 px) and Chilly Filly (52 px) side by side, plus the gap and the margins.</summary>
    private static double ColumnWidth(int scale) => 88 * scale + 28;

    private void UpdateDeputyColumn()
    {
        var show = _settings.ShowMascot && _deputyRoom;
        DeputyColumn.Width = new GridLength(show ? ColumnWidth(_mascotScale) : 0);
        Corner.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------- Pages ----------

    private void BuildNav()
    {
        var first = true;
        foreach (var page in Pages.All)
        {
            if (page.Name == "Settings") continue; // opens from the gear button
            var label = new TextBlock { Text = page.Name, FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            var button = new RadioButton { Content = label, GroupName = "Nav", Style = (Style)FindResource("NavButton"), ToolTip = page.Tip };
            var p = page;
            button.Checked += (_, _) => ShowPage(p, sayHello: !first);
            Nav.Children.Add(button);
            if (first) { button.IsChecked = true; first = false; }
        }
        SubTabs.SelectionChanged += (_, e) => { if (e.Source == SubTabs) RenderSelected(); };
    }

    /// <summary>The gear next to the network switch opens Settings. No sidebar tab stays selected.</summary>
    private void OnSettings(object sender, RoutedEventArgs e)
    {
        if (_page?.Name == "Settings") return;
        foreach (var child in Nav.Children) if (child is RadioButton r) r.IsChecked = false;
        ShowPage(Pages.All.First(p => p.Name == "Settings"), sayHello: true);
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

    /// <summary>Draws the visible subtab again. Settings pages are not redrawn on a sensor tick (the user may be typing).</summary>
    private void RenderSelected(bool fromTick = false)
    {
        if (fromTick && _page?.Name == "Settings") return;
        // Do not replace the controls while the user clicks or reads a hover text: the click or the text would be lost.
        if (fromTick && (Mouse.LeftButton == MouseButtonState.Pressed || Mouse.Captured is not null || _toolTipOpen)) return;
        if (fromTick && _snapRec is null && SubTabs.SelectedItem is TabItem { Tag: SubPage { Name: "Snapshots" } }) return; // keeps the pickers still
        if (_page is null || SubTabs.SelectedItem is not TabItem { Tag: SubPage sub, Content: ContentControl host }) return;
        if (!fromTick) _toolTipOpen = false; // the old controls (and their hover text) are gone now
        host.Content = Build(_page.Name, sub);
    }

    private UIElement Build(string page, SubPage sub) => (page, sub.Name) switch
    {
        ("Dashboard", "Overview") => Overview(),
        ("My Parts", _) => MyParts(sub.Name),
        ("All Sensors", _) => AllSensors(sub.Name),
        ("Alerts", "Active Now") => ActiveAlerts(),
        ("Alerts", "Past Alerts") => PastAlerts(),
        ("Alerts", "Fix My Cooling") => FixMyCooling(),
        ("Dashboard", "Sheriff Badges") => SheriffBadges(),
        ("Dashboard", "Last Rodeo") when ComingSoon.On => ComingSoon.Card("Rodeo Mode", "Rodeo Mode records the temperatures while you play and shows a short report after the game. It comes in the next update."),
        ("History", "Rodeo Sessions") when ComingSoon.On => ComingSoon.Card("Rodeo Mode", "Rodeo Mode records the temperatures while you play and shows a short report after the game. It comes in the next update."),
        ("Settings", "Rodeo Mode") when ComingSoon.On => ComingSoon.Card("Rodeo Mode", "Rodeo Mode records the temperatures while you play and shows a short report after the game. It comes in the next update."),
        ("History", "Daily Roundups") when ComingSoon.On => ComingSoon.Card("Daily Roundup", "One short note per day: highest temperatures, alerts and game time. I keep your alert counts from now on, so the first roundups have data. It comes in the next update."),
        ("Dashboard", "Last Rodeo") => _rodeos.Count == 0 ? RodeoEmpty() : RodeoCard(_rodeos[0]),
        ("History", "Last Hour") => HistoryView(k => _hist.LastHour(k, DateTime.Now), "HH:mm"),
        ("History", "Today") => HistoryView(k => _hist.Today(k, DateTime.Now), "HH:mm"),
        ("History", "This Week") => HistoryView(k => _hist.ThisWeek(k, DateTime.Now), "ddd d MMM"),
        ("History", "Rodeo Sessions") => RodeoList(),
        ("History", "Daily Roundups") => RoundupList(),
        ("History", "Snapshots") => Snapshots(),
        ("Drive Health", _) => DriveHealth(sub.Name),
        ("Settings", "Warning Lines") => WarningLines(),
        ("Settings", "Mascot and Sounds") => MascotSettings(),
        ("Settings", "Rodeo Mode") => RodeoSettings(),
        ("Settings", "Display") => Display(),
        ("Settings", "Report and Request") => ReportAndRequest(),
        ("Settings", "About") => About(),
        _ => Views.Note(sub.Shows),
    };

    private UIElement Waiting() => Views.Note(_started ? "No values here. Your PC may not report this, or I may need admin rights (Settings > About)." : "Starting the sensors...");

    private UIElement MyParts(string sub)
    {
        var type = sub switch
        {
            "CPU" => PartType.Cpu,
            "Graphics Card" => PartType.Gpu,
            "RAM" => PartType.Memory,
            "Motherboard" => PartType.Motherboard,
            "Drives" => PartType.Storage,
            _ => (PartType?)null,
        };
        var panel = new StackPanel();
        if (type is null) // Fans: every fan sensor
        {
            var fans = _readings.Where(r => r.Type == ValueType.Fan).ToList();
            if (fans.Count == 0 && _sensors.Fans().Count == 0) return Views.Note("No fan reports its speed.", "Many fans are not connected to a sensor, or I need admin rights to read the motherboard (Settings > About).");
            panel.Children.Add(FanControlCard());
            panel.Children.Add(Views.Card(Views.SensorTable(fans, _settings.Unit)));
            return panel;
        }
        if (type == PartType.Gpu) panel.Children.Add(StressCard());
        foreach (var part in _readings.Where(r => r.Part == type).GroupBy(r => r.PartId).OrderBy(g => type == PartType.Storage ? DriveLetters.ForPart(g.Key) ?? "~" : "", StringComparer.OrdinalIgnoreCase))
        {
            var body = new StackPanel();
            var title = type == PartType.Storage && DriveLetters.ForPart(part.Key) is { } letters ? $"{letters} drive · {part.First().PartName}" : part.First().PartName;
            body.Children.Add(Views.Text(title, 16, "SandBrush", true));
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
            "Load and Power" => r => r.Type is ValueType.Load or ValueType.Power,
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

    /// <summary>The cooling checkup: problems found now, each with why and the steps to fix it by hand.</summary>
    private UIElement FixMyCooling()
    {
        if (_main.Count == 0) return Waiting();
        var parts = _main.Select(m => new CowboyCooling.Core.Checkup.CheckPart(m.Part, m.Level, m.Lines.Lines)).ToList();
        var findings = CowboyCooling.Core.Checkup.CoolingCheckup.Run(parts, _readings, c => Temperature.Format(c, _settings.Unit));
        var panel = new StackPanel();
        panel.Children.Add(Views.Note("Steps to fix what I see now. Check again while a game runs.",
            "I look at the values now and give steps that you do by hand. This checkup changes nothing on your PC. Most cooling problems show up under load, so look again while a game runs."));
        foreach (var f in findings)
        {
            var body = new StackPanel();
            var (word, brush, tip) = f.Level switch
            {
                CowboyCooling.Core.Checkup.FindingLevel.Urgent => ("Act now", "DangerBrush", "Do these steps now. A part is at its Danger line."),
                CowboyCooling.Core.Checkup.FindingLevel.Check => ("Check this", "WarmBrush", "Not an emergency. Do these steps when you can."),
                _ => ("Tip", "OkBrush", "Good habits that keep a PC cool."),
            };
            body.Children.Add(new WrapPanel { Children = { Views.Tag(word, Views.Res(brush), Views.Res("OnAccentBrush"), tip) } });
            body.Children.Add(Views.Text(f.Title, 16, "SandBrush", true));
            body.Children.Add(Views.Text(f.Why, 13, "MutedBrush"));
            for (var i = 0; i < f.Steps.Count; i++)
            {
                var step = Views.Text($"{i + 1}. {f.Steps[i]}", 13);
                step.Margin = new Thickness(0, 4, 0, 0);
                body.Children.Add(step);
            }
            panel.Children.Add(Views.Card(body));
        }
        if (FanSuggestionCard() is { } fanCard) panel.Children.Insert(1, fanCard);
        panel.Children.Insert(1, DustCard());
        return panel;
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
        if (_posters.Count == 0) return Views.Note("No wanted posters yet. When a part gets Hot or goes to Danger, I put up a poster here.");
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

    private UIElement RodeoEmpty() => Views.Note(_settings.RodeoMode
        ? (_rodeo.Running ? $"A rodeo is running now ({_rodeo.Game}). The report shows here after the game closes." : "No rodeo yet. Start a game: I record the temperatures while it runs and show a short report here after it closes.")
        : "Rodeo Mode is off. Turn it on in Settings > Rodeo Mode.");

    private UIElement RodeoCard(RodeoReport r)
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text(r.Game, 18, "SandBrush", true));
        body.Children.Add(Views.Text($"{r.Start:g}, {(int)r.Length.TotalMinutes} minutes", 12, "MutedBrush"));
        foreach (var p in r.Parts.OrderByDescending(p => p.MaxC))
        {
            var line = $"{p.Label}: highest {Temperature.Format(p.MaxC, _settings.Unit)}, average {Temperature.Format(p.AvgC, _settings.Unit)}";
            if (p.HotSeconds > 0) line += $", Hot or Danger for {p.HotSeconds / 60} min {p.HotSeconds % 60} s";
            body.Children.Add(Views.Text(line, 13));
        }
        return Views.Card(body);
    }

    private UIElement RodeoList()
    {
        if (_rodeos.Count == 0) return RodeoEmpty();
        var panel = new StackPanel();
        foreach (var r in _rodeos) panel.Children.Add(RodeoCard(r));
        return panel;
    }

    private UIElement HistoryView(Func<string, IReadOnlyList<HistoryPoint>> pick, string timeFormat)
    {
        var panel = new StackPanel();
        foreach (var (p, lines, _, key) in _main)
        {
            var points = pick(key);
            if (points.Count == 0) continue;
            var body = new StackPanel();
            body.Children.Add(Views.Text($"{Label(p)}: highest {Temperature.Format(points.Max(x => x.MaxC), _settings.Unit)}", 15, "SandBrush", true));
            body.Children.Add(Views.Chart(points, lines.Lines, _settings.Unit, timeFormat, IsTall ? 300 : 160));
            panel.Children.Add(Views.Card(body));
        }
        if (panel.Children.Count == 0) return Views.Note("No history yet. I save a point every 10 seconds while the program runs. History stays on this PC.");
        panel.Children.Insert(0, Views.Note("The line shows the highest temperature in each time slot. History stays on this PC and is never sent."));
        return panel;
    }

    private UIElement DriveHealth(string sub)
    {
        var panel = new StackPanel();
        foreach (var drive in _readings.Where(r => r.Part == PartType.Storage).GroupBy(r => r.PartId).OrderBy(g => DriveLetters.ForPart(g.Key) ?? "~", StringComparer.OrdinalIgnoreCase))
        {
            var list = drive.ToList();
            double? Value(string name) => list.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
            var body = new StackPanel();
            body.Children.Add(Views.Text(DriveLetters.ForPart(drive.Key) is { } letters ? $"{letters} drive · {list[0].PartName}" : list[0].PartName, 16, "SandBrush", true));
            var spare = Value("Available Spare");
            var spareLimit = Value("Available Spare Threshold");
            var used = Value("Percentage Used");
            switch (sub)
            {
                case "Health":
                {
                    var problem = spare is { } s && spareLimit is { } sl && s <= sl;
                    var worn = used is >= 100;
                    var result = HealthOf(drive.Key, problem || worn);
                    var tags = new WrapPanel();
                    tags.Children.Add(result.Level switch
                    {
                        DriveVerdict.Bad => Views.Tag("! Drive reports problems", Views.Res("DangerBrush"), Views.Res("OnAccentBrush"), "The drive reports damage or the end of its life. Back up your files soon and plan a new drive."),
                        DriveVerdict.Caution => Views.Tag("! Check this drive", Views.Res("WarmBrush"), Views.Res("OnAccentBrush"), "The drive reports early signs of wear or damage. Back up your important files and look here again in a few days."),
                        DriveVerdict.Good => Views.Tag("✓ Drive is healthy", Views.Res("OkBrush"), Views.Res("OnAccentBrush"), "The drive's own health check and its damage counters show no problem."),
                        _ => Views.Tag("Unknown", Views.Res("InputBrush"), Views.Res("SandBrush"), SensorService.IsAdmin
                            ? "This drive does not report health values that I can read."
                            : "SATA SSDs and hard disks give their health only to programs with admin rights. Click ⓘ on the CPU card and restart with admin rights to see it."),
                    });
                    body.Children.Add(tags);
                    foreach (var reason in result.Reasons) body.Children.Add(Views.Text(reason, 13));
                    break;
                }
                case "Wear and Life":
                    var lifeLeft = _driveHealth.FirstOrDefault(h => h.PartId == drive.Key)?.LifeLeft;
                    body.Children.Add(Views.Text(used is { } u ? $"Write life used: {u:0} % (about {Math.Max(0, 100 - u):0} % left)"
                        : lifeLeft is { } ll ? $"Write life left: {ll:0} %" : "Write life used: not reported", 13));
                    body.Children.Add(Views.Text(spare is { } sp ? $"Spare space left: {sp:0} %" : "Spare space left: not reported", 13));
                    var written = Value("Data Written");
                    body.Children.Add(Views.Text(written is { } wr ? $"Data written in total: {wr:0} GB" : "Data written in total: not reported", 13));
                    break;
                default:
                    body.Children.Add(Views.SensorTable(list, _settings.Unit));
                    break;
            }
            panel.Children.Add(Views.Card(body));
        }
        return panel.Children.Count == 0 ? Waiting() : panel;
    }

    private UIElement MascotSettings()
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text("Deputy and Chilly Filly", 15, "SandBrush", true));
        var b = new Button { Content = _settings.ShowMascot ? "Hide them" : "Show them", Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 12) };
        b.Click += (_, _) =>
        {
            _settings.ShowMascot = !_settings.ShowMascot; _settings.Save();
            UpdateDeputyColumn();
            RenderSelected();
        };
        body.Children.Add(b);
        body.Children.Add(Views.Text("Holiday costumes", 15, "SandBrush", true));
        body.Children.Add(Views.Text("From one week before a holiday to one day after it, Deputy and Chilly Filly wear a costume and the background changes: Halloween, Christmas, New Year, Valentine's Day, St. Patrick's Day, Easter, 4th of July and Thanksgiving. I use only the clock of this PC."
            + (HolidayCostume.Current != Holiday.None ? $" Now: {Holidays.Name(HolidayCostume.Current)}." : ""), 12, "MutedBrush"));
        var hc = new Button { Content = _settings.HolidayCostumes ? "Turn costumes off" : "Turn costumes on", Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 12) };
        hc.Click += (_, _) => { _settings.HolidayCostumes = !_settings.HolidayCostumes; _settings.Save(); HolidayCostume.Refresh(); RenderSelected(); };
        body.Children.Add(hc);
        if (!ComingSoon.On)
        {
            body.Children.Add(Views.Text("Daily Roundup", 15, "SandBrush", true));
            body.Children.Add(Views.Text("At the first start of a day, I tell you about the last day: highest temperatures, alerts and game time. The roundups stay in History > Daily Roundups.", 12, "MutedBrush"));
            var dr = new Button { Content = _settings.DailyRoundup ? "Turn the roundup off" : "Turn the roundup on", Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 12) };
            dr.Click += (_, _) => { _settings.DailyRoundup = !_settings.DailyRoundup; _settings.Save(); RenderSelected(); };
            body.Children.Add(dr);
        }
        body.Children.Add(Views.Text("8-bit sounds", 15, "SandBrush", true));
        body.Children.Add(Views.Text("A short 8-bit sound when a part gets Hot or reaches Danger, and when all is quiet again. Off by default.", 12, "MutedBrush"));
        var sw = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var sb = new Button { Content = _settings.Sounds ? "Turn sounds off" : "Turn sounds on", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8) };
        sb.Click += (_, _) => { _settings.Sounds = !_settings.Sounds; _settings.Save(); if (_settings.Sounds) Sounds.Play(Sounds.Kind.AllClear); RenderSelected(); };
        sw.Children.Add(sb);
        foreach (var (text, kind) in new[] { ("Play Hot", Sounds.Kind.Hot), ("Play Danger", Sounds.Kind.Danger) })
        {
            var t = new Button { Content = text, Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8), ToolTip = "Plays the sound one time, so you know what it sounds like." };
            t.Click += (_, _) => Sounds.Play(kind);
            sw.Children.Add(t);
        }
        body.Children.Add(sw);
        return Views.Card(body);
    }

    private UIElement RodeoSettings()
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text("Rodeo Mode is " + (_settings.RodeoMode ? "ON" : "OFF"), 15, "SandBrush", true));
        body.Children.Add(Views.Text("When a game runs, I record the temperatures and show a short report after it closes. I find games by their program folder (for example Steam or Epic Games folders) on this PC only. I never read a game's memory, and I send nothing.", 13));
        var b = new Button { Content = _settings.RodeoMode ? "Turn Rodeo Mode off" : "Turn Rodeo Mode on", Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        b.Click += (_, _) => { _settings.RodeoMode = !_settings.RodeoMode; _settings.Save(); if (!_settings.RodeoMode) EndRodeo(); RenderSelected(); };
        body.Children.Add(b);
        return Views.Card(body);
    }

    private UIElement WarningLines()
    {
        var panel = new StackPanel();
        panel.Children.Add(Views.Note("Set your own warning lines (in °C). Reset gives back the default lines.",
            "A part goes up a level only when it stays above the line for 10 seconds. It goes down again at 3 °C (5 °F) under the line."));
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
            body.Children.Add(LineEditor(kind, lines.Lines));
            panel.Children.Add(Views.Card(body));
        }
        return panel;
    }

    private UIElement LineEditor(string kind, ThresholdSet current)
    {
        var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        TextBox Box(string label, double value)
        {
            row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 8), Foreground = Views.Res("MutedBrush") });
            var box = new TextBox { Text = value.ToString("0"), Width = 56, Margin = new Thickness(0, 0, 12, 8), Background = Views.Res("InputBrush"), Foreground = Views.Res("TextBrush"), BorderBrush = Views.Res("LineBrush"), Padding = new Thickness(6, 3, 6, 3) };
            row.Children.Add(box);
            return box;
        }
        var warm = Box("Warm °C", current.Warm);
        var hot = Box("Hot °C", current.Hot);
        var danger = Box("Danger °C", current.Danger);
        var save = new Button { Content = "Save", Style = (Style)FindResource("MainButton"), Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 4, 12, 4) };
        save.Click += (_, _) =>
        {
            if (!double.TryParse(warm.Text, out var w) || !double.TryParse(hot.Text, out var h) || !double.TryParse(danger.Text, out var d)
                || !new ThresholdSet(w, h, d).IsValid || w < 20 || d > 130)
            {
                MessageDialog.Show(this, "Lines not saved", "Please type whole numbers in °C that go up: Warm, then Hot, then Danger (between 20 and 130).");
                return;
            }
            _settings.UserLines[kind] = new ThresholdSet(w, h, d); _settings.Save();
            MessageDialog.Show(this, "Lines saved", $"I now use your lines for this part: Warm {w:0} °C, Hot {h:0} °C, Danger {d:0} °C.");
            Evaluate(); RenderSelected();
        };
        row.Children.Add(save);
        if (_settings.UserLines.ContainsKey(kind))
        {
            var reset = new Button { Content = "Reset", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 4, 12, 4) };
            reset.Click += (_, _) => { _settings.UserLines.Remove(kind); _settings.Save(); MessageDialog.Show(this, "Lines reset", "I use the lines from the data again for this part."); Evaluate(); RenderSelected(); };
            row.Children.Add(reset);
        }
        return row;
    }

    private UIElement Display()
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text("Colors", 15, "SandBrush", true));
        var themes = new WrapPanel { Margin = new Thickness(0, 6, 0, 12) };
        foreach (var (text, mode, tip) in new[]
        {
            ("Same as Windows", "windows", "Uses light colors when Windows apps are light, and dark colors when they are dark. Changes by itself when you change Windows."),
            ("Dark (Turquoise night)", "dark", "Dark turquoise desert night colors. Good in a dark room."),
            ("Light (Sagebrush day)", "light", "Light sage and turquoise day colors. Good in a bright room."),
        })
        {
            var b = new Button { Content = text, ToolTip = tip, Style = (Style)FindResource(_settings.ThemeMode == mode ? "MainButton" : "GhostButton"), Margin = new Thickness(0, 0, 8, 8) };
            b.Click += (_, _) => { Log.Info("Theme: " + mode); _settings.ThemeMode = mode; _settings.Save(); Theme.Apply(Theme.IsLight(mode)); RenderSelected(); };
            themes.Children.Add(b);
        }
        body.Children.Add(themes);
        body.Children.Add(Views.Text("Watch Strip", 15, "SandBrush", true));
        var stripNote = Views.Text("A small always-on-top window with the live temperatures.", 12, "MutedBrush");
        stripNote.ToolTip = "Put it on a second monitor (for example a vertical one) while you play. Drag it to move it. Right-click it to close it.";
        body.Children.Add(stripNote);
        var strip = new Button { Content = _strip is null ? "Open the Watch Strip" : "Close the Watch Strip", Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 12) };
        strip.Click += OnStrip;
        body.Children.Add(strip);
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
        body.Children.Add(UpdateButton());
        body.Children.Add(Views.Text("I change fan speeds only after you click Yes, and I give the fans back to the BIOS when you exit. I never change clocks, voltages, BIOS, drivers or Windows settings. I send nothing about your PC. Online, I only download the parts list and send reports when you click Send.", 13));
        body.Children.Add(Views.Text(TempData.DownloadedAt is { } at ? $"\nParts list downloaded: {at:g}" : "\nParts list: not downloaded yet (go Online). Until then, the warning lines are a general estimate.", 13, "MutedBrush"));
        body.Children.Add(Views.Text(SensorService.IsAdmin ? "\nAdmin rights: yes (CPU and motherboard sensors can be read)." : "\nAdmin rights: no. The CPU temperature and motherboard sensors need admin rights.", 13, "MutedBrush"));
        var always = new Button
        {
            Content = _settings.StartWithAdmin ? "Stop starting with admin rights" : "Always start with admin rights",
            Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0),
            ToolTip = "On: each start asks Windows for admin rights, so I can read the CPU temperature. Windows shows its prompt each time. Off: I start without admin rights.",
        };
        always.Click += (_, _) =>
        {
            _settings.StartWithAdmin = !_settings.StartWithAdmin;
            _settings.Save();
            MessageDialog.Show(this, "Saved", _settings.StartWithAdmin
                ? "From the next start, I ask Windows for admin rights."
                : "From the next start, I start without admin rights. The CPU temperature then needs a restart with admin rights.");
            RenderSelected();
        };
        body.Children.Add(always);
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
        var logs = LogButton(); logs.Margin = new Thickness(0, 10, 0, 0);
        body.Children.Add(logs);
        body.Children.Add(Views.Text("\nLicenses: Rye font by Sorkin Type and Zilla Slab font by Mozilla (SIL Open Font License 1.1). LibreHardwareMonitor (Mozilla Public License 2.0). Vortice.Windows for the Graphics Card stress test (MIT License).", 12, "MutedBrush"));
        return Views.Card(body);
    }

    // ---------- Reports ----------

    /// <summary>The ⓘ on the CPU card: says why the temperature is missing and offers the one step that fixes it.</summary>
    private async void ExplainCpuTemp()
    {
        if (!SensorService.HasPawnIo)
        {
            var go = MessageDialog.Choose(this, "No CPU temperature",
                "I read the sensors with LibreHardwareMonitor. It reads the CPU through PawnIO, a free and signed driver. PawnIO is not installed on this PC.\n\n" +
                "Click Install PawnIO: I download the official setup (about 3 MB), check its signature and start it. Windows asks for admin rights, and you click through the PawnIO setup.",
                "Install PawnIO", "Open the PawnIO page", "Close");
            if (go == 1) OpenLink(PawnIoSetup.Page);
            if (go != 0 || !Network.Check(this, "download the PawnIO setup")) return;
            Corner.Say("Fetching PawnIO for you, partner. Hold your horses.");
            var problem = await PawnIoSetup.RunAsync();
            if (problem is null)
                MessageDialog.Show(this, "PawnIO setup started",
                    "The PawnIO setup is open. Finish it, then click ⓘ on the CPU card again. I restart with admin rights and read the CPU temperature.");
            else
                MessageDialog.Show(this, "PawnIO was not installed", problem + "\n\nYou can also get it from the PawnIO page: " + PawnIoSetup.Page);
            return;
        }
        if (SensorService.IsAdmin)
        {
            // PawnIO came after the start: the sensors find it only at the next start.
            if (MessageDialog.Ask(this, "No CPU temperature",
                    "PawnIO is installed now. I find it only when I start again.\n\nClick Restart. I start again with admin rights and read the CPU temperature.",
                    "Restart", "Close"))
                RestartAsAdmin();
            return;
        }
        if (MessageDialog.Ask(this, "No CPU temperature",
                "Windows lets programs read the CPU temperature only with admin rights.\n\n" +
                "Click Restart, then click Yes in the Windows prompt. With admin rights I only read more sensors.",
                "Restart with admin rights", "Close"))
            RestartAsAdmin();
    }

    private void OpenLink(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception ex) { Log.Warn("Link did not open: " + ex.Message); }
    }

    private Button LogButton()
    {
        var b = new Button { Content = "Open log folder", Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 8, 8),
            ToolTip = "The log lists errors and main actions of the last 7 days. It stays on this PC. A bug report can add it, and you see the text first." };
        b.Click += (_, _) =>
        {
            try { System.IO.Directory.CreateDirectory(Log.Folder); Process.Start(new ProcessStartInfo("explorer.exe", Log.Folder) { UseShellExecute = true }); }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or System.IO.IOException) { Log.Warn("Log folder did not open: " + ex.Message); }
        };
        return b;
    }

    private UIElement ReportAndRequest()
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text("Tell me what to fix or what to add. You see the full text before it is sent.", 13));
        var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        var bug = new Button { Content = "Report a Bug", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8), ToolTip = "Something does not work right? Tell Deputy what happened." };
        bug.Click += OnReportBug;
        var idea = new Button { Content = "Request a Feature", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8), ToolTip = "Have an idea that would make Cowboy Cooling better? Tell Deputy." };
        idea.Click += OnRequestFeature;
        row.Children.Add(bug);
        row.Children.Add(idea);
        row.Children.Add(LogButton());
        body.Children.Add(row);
        return Views.Card(body);
    }

    private void OnReportBug(object sender, RoutedEventArgs e) => new ReportDialog(this, ReportKind.Bug).ShowDialog();

    private void OnRequestFeature(object sender, RoutedEventArgs e) => new ReportDialog(this, ReportKind.Feature).ShowDialog();
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.Sensors;
using CowboyCooling.Core.Stress;

namespace CowboyCooling.App;

/// <summary>
/// Short graphics card stress test (owner 2026-11-30: GPU only, 3 minutes, strict stop rules, warning with a
/// check box first). Only load: no clock, voltage, power limit or fan changes.
/// </summary>
public partial class MainWindow
{
    private GpuStress? _stress;
    private DateTime _stressStart;
    private int _stressMissing;
    private double _stressMax = double.MinValue, _stressSum;
    private int _stressCount;
    private double? _stressFanMax;
    private string? _stressPart;
    private (StressStop Stop, double MaxC, double AvgC, double? FanMax, TimeSpan Time, string Card)? _stressResult;
    private DateTime _stressLastTick;
    private bool _stressStarted; // false while the card is still starting the load
    private DispatcherTimer? _stressGuard;
    private readonly HashSet<int> _keysDown = new();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    /// <summary>The real graphics cards (graphics in the CPU is left out: the test never loads it).</summary>
    private List<(MainPart Part, PartLines Lines, AlertLevel Level, string Key)> StressCards() =>
        _main.Where(m => m.Part.Kind == "gpu" && !MainParts.IsBuiltInGraphics(m.Part.PartName)).ToList();

    private static string Temp(double c, TempUnit unit) => double.IsNaN(c) || c == double.MinValue ? "–" : Temperature.Format(c, unit);

    private const string StressWarning =
        "This is a stress test. It puts your Graphics Card under full load on purpose for 3 minutes.\n\n"
        + "A stress test can cause crashes or shutdowns, and in rare cases it can damage parts. You run it at your own risk. "
        + "Cowboy Cooling and its makers are not responsible for any damage or data loss.\n\n"
        + "Before you start:\n• Save your work.\n• Close games and other programs.\n• Stay at the PC.\n\n"
        + "I stop the test at once if the card reaches its Hot line, if a card fan stops while the card is warm, "
        + "or if I cannot read the temperature. Press any key to stop it yourself.";

    private (MainPart Part, ThresholdSet Lines)? StressGpu()
    {
        var gpus = StressCards();
        if (gpus.Count == 0) return null;
        var pick = _stressPart is null ? gpus[0] : gpus.FirstOrDefault(m => m.Part.PartName == _stressPart);
        return pick.Part is null ? null : (pick.Part, pick.Lines.Lines);
    }

    /// <summary>My parts > Graphics card: the stress test card (start, live values, or the last result).</summary>
    private UIElement StressCard()
    {
        if (ComingSoon.On)
            return ComingSoon.Card("Graphics Card Stress Test", "A short 3-minute heat test for the Graphics Card that stops at once at Hot or Danger. It comes in the next update.");
        var body = new StackPanel();
        body.Children.Add(Views.Text("Short stress test", 16, "SandBrush", true));
        if (_stress is { Running: true } && StressGpu() is { } g)
        {
            var left = TimeSpan.FromSeconds(Math.Max(0, StressRules.DurationSeconds - (DateTime.Now - _stressStart).TotalSeconds));
            body.Children.Add(Views.Text($"Running on {_stress.CardName}. Time left: {left:m\\:ss}", 13, "MutedBrush"));
            body.Children.Add(Views.Text(g.Part.TempC is { } t ? Temperature.Format(t, _settings.Unit) : "–", 36, "TextBrush", true));
            body.Children.Add(Views.Text($"Highest {Temp(_stressMax, _settings.Unit)} · Hot line {Temperature.Format(g.Lines.Hot, _settings.Unit)}"
                + (_stressFanMax is { } f ? $" · Fan {f:0} RPM" : ""), 12, "MutedBrush"));
            var stop = new Button { Content = "Stop the test", Style = (Style)FindResource("MainButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
            stop.Click += (_, _) => EndStress(StressStop.User);
            body.Children.Add(stop);
            return Views.Card(body);
        }
        body.Children.Add(Views.Text("Puts your Graphics Card under full load for 3 minutes and shows how well its cooling holds up. It changes no settings. It only makes the card work hard.", 13, "MutedBrush"));
        if (_stressResult is { } r)
        {
            body.Children.Add(Views.Text($"Last test ({r.Card}): highest {Temp(r.MaxC, _settings.Unit)}, average {Temp(r.AvgC, _settings.Unit)}"
                + (r.FanMax is { } fm ? $", fan up to {fm:0} RPM" : "") + $", ran {r.Time:m\\:ss}.", 13));
            body.Children.Add(Views.Text(StressRules.Explain(r.Stop), 12, "MutedBrush"));
        }
        var start = new Button { Content = "Start the stress test", Style = (Style)FindResource("GhostButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0),
            ToolTip = "Opens a warning first. Nothing starts until you tick \"I understand\" and click Start." };
        start.Click += async (_, _) => await StartStressAsync();
        body.Children.Add(start);
        return Views.Card(body);
    }

    private async Task StartStressAsync()
    {
        if (_stress is not null) return;
        if (StressGpu() is not { } g || g.Part.TempC is null)
        {
            MessageDialog.Show(this, "No temperature", "I cannot read the Graphics Card temperature, so I cannot run the test. I never run a test blind.");
            return;
        }
        if (g.Part.TempC >= g.Lines.Warm)
        {
            MessageDialog.Show(this, "Too warm to start", $"Your Graphics Card is already at {Temperature.Format(g.Part.TempC.Value, _settings.Unit)}. Let it cool down under {Temperature.Format(g.Lines.Warm, _settings.Unit)} first.");
            return;
        }
        if (!MessageDialog.AskWithCheck(this, "Stress test: read this first", StressWarning,
                "I understand the risks. I run this test at my own risk.", "Start", "Cancel")) return;

        // Two cards with the same name: I cannot tell which one I load and which one I watch.
        if (StressCards().Count(c => c.Part.PartName == g.Part.PartName) > 1)
        {
            MessageDialog.Show(this, "Two cards with the same name", "This PC has two Graphics Cards with the same name, so I cannot be sure which card I load and which one I watch. I never run a test that I cannot watch.");
            return;
        }
        var stress = new GpuStress();
        _stress = stress;
        _stressStarted = false;
        // With two or more cards, the loaded card must be the one whose temperature I watch.
        var error = await stress.StartAsync(g.Part.PartName, mustMatch: StressCards().Count > 1, StressRules.DurationSeconds + 10);
        if (error is not null)
        {
            stress.Dispose();
            if (ReferenceEquals(_stress, stress)) _stress = null;
            Log.Warn("Stress test did not start: " + error);
            MessageDialog.Show(this, "The test did not start", error);
            return;
        }
        if (!ReferenceEquals(_stress, stress) || _closing) { stress.Dispose(); return; } // stopped or closed while starting
        _stressStarted = true;
        _stressPart = g.Part.PartName;
        _stressStart = DateTime.Now;
        Log.Info("Stress test start");
        _stressMissing = 0; _stressMax = double.MinValue; _stressSum = 0; _stressCount = 0; _stressFanMax = null;
        _timer.Interval = TimeSpan.FromSeconds(1); // read every second during the test
        PreviewKeyDown += OnStressKey;
        // A guard on its own timer: time limit, any key (also in other windows), and no sensor ticks.
        _stressLastTick = DateTime.Now;
        _keysDown.Clear();
        for (var k = 8; k < 255; k++) if (GetAsyncKeyState(k) < 0) _keysDown.Add(k);
        _stressGuard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) }; // fast enough to see a short key tap
        _stressGuard.Tick += (_, _) => GuardStress();
        _stressGuard.Start();
        Corner.Say("Saddle up! Full load for 3 minutes. Press any key to stop.");
        RenderSelected();
    }

    private void OnStressKey(object sender, KeyEventArgs e) { e.Handled = true; EndStress(StressStop.User); }

    /// <summary>Runs 5 times a second during the test, also when a sensor tick fails or hangs.</summary>
    private void GuardStress()
    {
        if (_stress is not { } s || !_stressStarted) return;
        if (!s.Running) { EndStress(s.ReachedLimit ? StressStop.Done : StressStop.Error); return; }
        if ((DateTime.Now - _stressStart).TotalSeconds >= StressRules.DurationSeconds) { EndStress(StressStop.Done); return; }
        if (DateTime.Now - _stressLastTick > TimeSpan.FromSeconds(10)) { EndStress(StressStop.NoTemperature); return; }
        // Any key, in any window: a key that goes down now (keys held at the start do not count).
        for (var k = 8; k < 255; k++)
        {
            var down = GetAsyncKeyState(k) < 0;
            if (down && _keysDown.Add(k)) { EndStress(StressStop.User); return; }
            if (!down) _keysDown.Remove(k);
        }
    }

    /// <summary>Runs on each sensor tick during the test.</summary>
    private void WatchStress()
    {
        if (_stress is null || !_stressStarted) return;
        if (!_stress.Running) { EndStress(_stress.ReachedLimit ? StressStop.Done : StressStop.Error); return; }
        _stressLastTick = DateTime.Now;
        var g = StressGpu();
        var temp = g?.Part.TempC;
        _stressMissing = temp is null ? _stressMissing + 1 : 0;
        if (temp is { } t) { _stressMax = Math.Max(_stressMax, t); _stressSum += t; _stressCount++; }
        // Only the fans of the tested card (an idle second card can stand still in zero-RPM mode).
        var fans = _readings.Where(r => r.Part == PartType.Gpu && r.Type == CowboyCooling.Core.Sensors.ValueType.Fan && r.PartName == _stressPart)
            .Select(r => r.Value).ToList();
        if (fans.Any(f => f is not null)) _stressFanMax = Math.Max(_stressFanMax ?? 0, fans.Max(f => f ?? 0));
        var stop = StressRules.Check(new StressSample((DateTime.Now - _stressStart).TotalSeconds, temp,
            g?.Lines.Hot ?? 0, g?.Lines.Danger ?? 0, fans), _stressMissing);
        if (stop != StressStop.None) EndStress(stop);
    }

    private void EndStress(StressStop stop)
    {
        if (_stress is null) return;
        var card = _stress.CardName ?? "Graphics Card";
        var failed = _stress.Failed;
        _stress.Stop();
        _stress = null;
        _stressStarted = false;
        _stressGuard?.Stop(); _stressGuard = null;
        PreviewKeyDown -= OnStressKey;
        _timer.Interval = TimeSpan.FromSeconds(_settings.UpdateSeconds);
        var time = DateTime.Now - _stressStart;
        var max = _stressCount > 0 ? _stressMax : double.NaN;
        var avg = _stressCount > 0 ? _stressSum / _stressCount : double.NaN;
        _stressResult = (stop, max, avg, _stressFanMax, time, card);
        var warm = StressGpu()?.Lines.Warm ?? 75;
        var verdict = _stressCount > 0 ? StressRules.Verdict(stop, max, warm) : "No verdict.";
        Log.Info($"Stress test end: {stop}{(failed is not null ? " (" + failed + ")" : "")}, highest {max:0.0} C, time {time:m\\:ss}");
        Corner.Say(stop is StressStop.Done ? "Test done, partner. The load is off." : "Whoa there! I stopped the test.");
        // Shown later and without locking the window: the sensor ticks and the fan curve go on at once.
        var title = stop is StressStop.Done or StressStop.User ? "Stress test finished" : "Stress test stopped";
        var text = StressRules.Explain(stop) + (failed is not null ? $" ({failed})" : "") + "\n\n"
            + (_stressCount > 0 ? $"Highest: {Temperature.Format(max, _settings.Unit)}\nAverage: {Temperature.Format(avg, _settings.Unit)}\n" : "")
            + (_stressFanMax is { } f ? $"Fan up to: {f:0} RPM\n" : "") + $"Time: {time:m\\:ss}\n\n" + verdict
            + "\n\nThe load is off. Your Graphics Card is back to normal.";
        Dispatcher.BeginInvoke(() => MessageDialog.ShowLater(this, title, text));
        RenderSelected();
    }
}

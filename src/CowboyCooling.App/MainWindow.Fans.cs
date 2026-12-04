using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.Fans;
using CowboyCooling.Core.Sensors;

namespace CowboyCooling.App;

/// <summary>
/// Fan control (owner rule 2026-11-30): I suggest a fan curve, show every change, and set the fans only after Yes.
/// Safety: never under the minimum speed, full speed when a part is Hot or Danger, Undo always there,
/// and the fans go back to the BIOS when the program closes (or crashes, or Windows logs off).
/// </summary>
public partial class MainWindow
{
    private (string Name, FanCurve Curve)? _fanPlan;
    private readonly Dictionary<string, double> _fanWritten = new();
    private bool _exitConfirmed;

    private void InitFans()
    {
        // Failsafe: give the fans back to the BIOS on every way out.
        AppDomain.CurrentDomain.UnhandledException += (_, _) => _sensors.ReleaseFans();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => _sensors.ReleaseFans();
        Application.Current.DispatcherUnhandledException += (_, _) => { StopFans(say: false); _stress?.Stop(); };
        // Log off or shut down: give the fans back and do not ask (Windows does not wait for a pop-up).
        Application.Current.SessionEnding += (_, _) => PrepareProgramExit();
        Closing += OnClosingFans;
    }

    /// <summary>Runs on each sensor tick while a fan plan is on.</summary>
    private void DriveFans()
    {
        if (_fanPlan is not { } plan) return;
        var worst = _main.Count == 0 ? AlertLevel.Ok : _main.Max(m => m.Level);
        var cpu = _main.FirstOrDefault(m => m.Part.Kind == "cpu").Part?.TempC;
        // Graphics card fans follow their OWN card. Graphics in the CPU has no fans of its own and is not used.
        var cards = _main.Where(m => m.Part.Kind == "gpu" && m.Part.TempC is not null && !MainParts.IsBuiltInGraphics(m.Part.PartName))
            .Select(m => m.Part).ToList();
        double? hottestCard = cards.Count == 0 ? null : cards.Max(c => c.TempC!.Value);
        var hottest = new[] { cpu, hottestCard }.Where(t => t is not null).Select(t => t!.Value).DefaultIfEmpty(double.NaN).Max();
        foreach (var fan in _sensors.Fans().Where(f => f.Supported))
        {
            var source = fan.Part == PartType.Gpu
                ? cards.FirstOrDefault(c => c.PartName == fan.PartName)?.TempC
                : double.IsNaN(hottest) ? null : hottest;
            if (source is null)
            {
                // No temperature to follow: the BIOS (or the card) decides. This is the safe choice.
                if (_fanWritten.Remove(fan.Id)) _sensors.ReleaseFan(fan.Id);
                continue;
            }
            var target = FanSafety.Target(plan.Curve, source.Value, worst, fan.Name);
            if (!FanSafety.ShouldWrite(_fanWritten.TryGetValue(fan.Id, out var last) ? last : null, target)) continue;
            if (_sensors.SetFan(fan.Id, target)) { _fanWritten[fan.Id] = target; Log.Info($"Fan set: {fan.Name} {target:0} %"); }
            else Log.Warn($"Fan could not be set: {fan.Name}");
        }
    }

    /// <summary>Before the program closes itself (update, restart with admin, log off): fans back to the BIOS, no close pop-up.</summary>
    private void PrepareProgramExit()
    {
        if (_fanPlan is not null || _fanWritten.Count > 0) StopFans(say: false);
        else _sensors.ReleaseFans();
        _exitConfirmed = true;
    }

    private void StopFans(bool say = true)
    {
        _fanPlan = null;
        _fanWritten.Clear();
        _sensors.ReleaseFans();
        Log.Info("Fans given back to the BIOS");
        if (say) Corner.Say("The fans are back in the hands of the BIOS, partner.");
    }

    /// <summary>Shows every change, and turns the plan on only after Yes.</summary>
    private void AskForFanPlan(string name, FanCurve curve)
    {
        var fans = _sensors.Fans();
        var ok = fans.Where(f => f.Supported).ToList();
        if (ok.Count == 0)
        {
            MessageDialog.Show(this, "No fans to set", NoFansText());
            return;
        }
        var lines = new List<string> { $"I want to set these fans to the \"{name}\" fan curve:", "" };
        foreach (var f in ok)
            lines.Add($"• {f.Name} ({PartLabel(f)}): now {(f.Percent is { } p ? $"{p:0} %" : "unknown")}. It will follow the {(f.Part == PartType.Gpu ? "Graphics Card" : "hottest part (CPU or Graphics Card)")}.");
        lines.Add("");
        lines.Add("Curve: " + string.Join(", ", curve.Points.Select(pt => $"{Temperature.Format(pt.TempC, _settings.Unit)} → {pt.Percent:0} %")) + ".");
        lines.Add("");
        lines.Add($"Safety: no fan goes under {FanSafety.MinPercent:0} % ({FanSafety.MinPumpPercent:0} % for a header that is named \"Pump\"). Is the pump of a liquid cooler on a normal fan header? Then do not use a fan curve here: set the pump in the BIOS. All fans go to 100 % when a part is Hot or in Danger. When you close Cowboy Cooling, the fans go back to your BIOS settings. Undo is always in My Parts > Fans.");
        var conflicts = FanConflicts.Find(Process.GetProcesses().Select(p => { try { return p.ProcessName; } catch (InvalidOperationException) { return ""; } }));
        if (conflicts.Count > 0)
            lines.Add($"\nWarning: {string.Join(", ", conflicts)} is open. It can also set the fans, and the two programs can fight. Close it first for the best result.");
        if (!MessageDialog.Ask(this, "Change the fan speeds?", string.Join("\n", lines), "Yes, set the fans", "No")) return;
        _fanPlan = (name, curve);
        _fanWritten.Clear();
        DriveFans();
        Corner.Say($"Fans saddled up: {name}. I keep an eye on them, partner.");
        MessageDialog.Show(this, "Fans changed", $"I set {ok.Count} fan(s) to the \"{name}\" curve. To undo, go to My Parts > Fans and click \"Give the fans back to the BIOS\".");
        RenderSelected();
    }

    private string NoFansText() => !SensorService.IsAdmin
        ? "Windows lets me set the motherboard fans only with admin rights. Restart me with admin rights (Settings > About), then try again."
        : "Your PC does not let programs set its fans, or the fans are not connected to a header that I can set.\n\nYou can set the fans by hand:\n1. Restart the PC and open the BIOS (often the Delete or F2 key at start).\n2. Find the fan settings (names like \"Q-Fan\", \"Smart Fan\" or \"Fan Control\").\n3. Pick a profile like \"Standard\", or set a curve: for example 40 °C → 35 %, 60 °C → 50 %, 70 °C → 70 %, 80 °C → 100 %.\n4. Save and exit.";

    private static string PartLabel(FanInfo f) => f.Part switch
    {
        PartType.Gpu => "Graphics Card",
        PartType.Motherboard => "motherboard",
        _ => f.PartName,
    };

    /// <summary>My parts > Fans: the fan speeds, plus fan control.</summary>
    private UIElement FanControlCard()
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text("Fan control", 16, "SandBrush", true));
        var fans = _sensors.Fans();
        body.Children.Add(Views.Text(_fanPlan is { } plan
            ? $"Cowboy Cooling sets the fans now: \"{plan.Name}\" curve. When you close the program, the fans go back to the BIOS."
            : "Your BIOS (or the Graphics Card) sets the fans now. I can suggest a fan curve and set it after you agree.", 13, "MutedBrush"));
        foreach (var f in fans)
        {
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            row.Children.Add(Views.Text($"{f.Name} ({PartLabel(f)}): {(f.Percent is { } p ? $"{p:0} %" : "–")}{(f.Rpm is { } r ? $", {r:0} RPM" : "")}  ", 13));
            row.Children.Add(f.Supported
                ? Views.Tag(f.Controlled ? "Set by me" : "BIOS", Views.Res(f.Controlled ? "AccentBrush" : "InputBrush"), Views.Res(f.Controlled ? "OnAccentBrush" : "TextBrush"),
                    f.Controlled ? "Cowboy Cooling sets this fan now." : "The BIOS or the card sets this fan now.")
                : Views.Tag("Not supported here", Views.Res("InputBrush"), Views.Res("MutedBrush"), "Your PC does not let programs set this fan. Set it in the BIOS."));
            body.Children.Add(row);
        }
        if (fans.Count == 0 || fans.All(f => !f.Supported))
        {
            body.Children.Add(Views.Text(NoFansText(), 12, "MutedBrush"));
            return Views.Card(body);
        }
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        foreach (var (name, curve, explain) in FanPresets.All)
        {
            var b = new Button { Content = name, ToolTip = explain, Style = (Style)FindResource(_fanPlan?.Name == name ? "MainButton" : "GhostButton"), Margin = new Thickness(0, 0, 8, 8) };
            b.Click += (_, _) => AskForFanPlan(name, curve);
            buttons.Children.Add(b);
        }
        if (_fanPlan is not null)
        {
            var undo = new Button { Content = "Give the fans back to the BIOS", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8), ToolTip = "Undo: the BIOS sets the fans again, as before." };
            undo.Click += (_, _) => { StopFans(); MessageDialog.Show(this, "Fans back to the BIOS", "Your BIOS sets the fans again, as before."); RenderSelected(); };
            buttons.Children.Add(undo);
        }
        body.Children.Add(buttons);
        return Views.Card(body);
    }

    /// <summary>Fix my cooling: a suggestion card when fans can be set.</summary>
    private UIElement? FanSuggestionCard()
    {
        if (_fanPlan is not null || !_sensors.Fans().Any(f => f.Supported)) return null;
        var worst = _main.Count == 0 ? AlertLevel.Ok : _main.Max(m => m.Level);
        var (name, curve) = FanPresets.Suggest(worst);
        var body = new StackPanel();
        body.Children.Add(new WrapPanel { Children = { Views.Tag("Suggestion", Views.Res("AccentBrush"), Views.Res("OnAccentBrush"), "I can do this for you, but only after you agree.") } });
        body.Children.Add(Views.Text($"Set the fans to the \"{name}\" curve", 16, "SandBrush", true));
        body.Children.Add(Views.Text(worst >= AlertLevel.Warm
            ? "Some parts are warm. Faster fans move more heat out of the case."
            : "A clear fan curve makes the fans speed up early when the parts get warm.", 13, "MutedBrush"));
        var b = new Button { Content = "Show me the changes", Style = (Style)FindResource("MainButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        b.Click += (_, _) => AskForFanPlan(name, curve);
        body.Children.Add(b);
        return Views.Card(body);
    }

    /// <summary>On close: if I changed the fans, ask first (owner rule 2026-11-30).</summary>
    private void OnClosingFans(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_exitConfirmed || _fanPlan is not { } plan) return;
        var choice = MessageDialog.Choose(this, "You changed the fan speeds",
            $"I set the fans to the \"{plan.Name}\" curve. When I close, the fans go back to your BIOS settings.\n\nThe BIOS keeps its own settings: I never write to the BIOS.",
            "Keep my fan speeds (go to the tray)", "Exit and give the fans back to the BIOS", "Show me how to put this in the BIOS", "Cancel");
        switch (choice)
        {
            case 0:
                e.Cancel = true;
                _closing = false;
                Hide();
                _tray.Notice("Cowboy Cooling is still running", "I keep your fan speeds. Double-click the tray icon to open me, or right-click > Exit.");
                break;
            case 1:
                StopFans(say: false);
                _exitConfirmed = true;
                break;
            case 2:
                e.Cancel = true;
                _closing = false;
                MessageDialog.Show(this, "Put your fan curve in the BIOS",
                    "Type these values into the BIOS fan settings. Then the BIOS keeps them, also without Cowboy Cooling.\n\n"
                    + string.Join("\n", plan.Curve.Points.Select(pt => $"• {Temperature.Format(pt.TempC, _settings.Unit)} → {pt.Percent:0} %"))
                    + "\n\n1. Restart the PC and open the BIOS (often the Delete or F2 key at start).\n2. Find the fan settings (names like \"Q-Fan\", \"Smart Fan\" or \"Fan Control\").\n3. Set the CPU fan and each case fan to a manual curve with the values above.\n4. Save and exit (often F10).");
                break;
            default:
                e.Cancel = true;
                _closing = false;
                break;
        }
    }
}

using System.Windows;
using System.Windows.Controls;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.History;
using CowboyCooling.Core.Sensors;

namespace CowboyCooling.App;

/// <summary>
/// Dust and paste reminder (roadmap part 2). Learns the calm temperature of the CPU and the Graphics Card day
/// by day, and says "time to clean the dust" when it slowly goes up. Optional reminder every 90 days.
/// </summary>
public partial class MainWindow
{
    /// <summary>Calm readings needed per day: about 10 calm minutes at any update speed.</summary>
    private int DustSamples => Math.Max(60, 600 / Math.Max(1, _settings.UpdateSeconds));

    private readonly DustWatch _dust = LocalStore.LoadDust();

    /// <summary>One reading for the dust check. Built-in graphics count with the CPU group only through the CPU itself.</summary>
    private void AddDust(MainPart p, double tempC, DateTime now)
    {
        var group = p.Kind == "cpu" ? "CPU" : p.Kind == "gpu" && !MainParts.IsBuiltInGraphics(p.PartName) ? "Graphics Card" : null;
        if (group is not null) _dust.Add(group, tempC, p.LoadPercent, now);
    }

    /// <summary>Runs every 5 minutes (with the history save). Deputy speaks at most once in 7 days.</summary>
    private void CheckDust()
    {
        var now = DateTime.Now;
        _dust.Trim(now);
        if (ComingSoon.On) { if (!ShotsMode) LocalStore.SaveDust(_dust); return; } // keeps learning, says nothing yet
        if (!ShotsMode && _dust.Check(now, DustSamples) is { } said)
        {
            Log.Info($"Dust check: {said.Rises.Count} rises, timed {said.Timed}");
            Corner.Say(said.Rises.Count > 0
                ? $"My trail notes say your {InSentence(said.Rises[0].Group)} runs {Delta(said.Rises[0].RiseC)} warmer at rest than a few weeks ago. Time to clean the dust, partner. The steps are in Alerts > Fix My Cooling."
                : $"It has been {_dust.ReminderDays} days since the last cleaning, partner. Time to blow the dust out. The steps are in Alerts > Fix My Cooling.");
        }
        if (!ShotsMode) LocalStore.SaveDust(_dust);
    }

    /// <summary>A difference in temperature ("6 °C", "11 °F").</summary>
    private string Delta(double c) => _settings.Unit == TempUnit.Fahrenheit ? $"{Math.Round(c * 1.8):0} °⁠F" : $"{Math.Round(c):0} °⁠C";

    private Border DustCard()
    {
        if (ComingSoon.On)
            return ComingSoon.Card("Dust Check", $"I learn your calm temperatures day by day and tell you when the PC slowly runs warmer: time to clean the dust. I am already learning ({_dust.CalmDayCount(DustSamples)} calm days so far). It comes in the next update.");
        var body = new StackPanel();
        body.Children.Add(Views.Text("Dust Check", 16, "SandBrush", true));
        var rises = new[] { "CPU", "Graphics Card" }.Select(g => _dust.Rise(g, DustSamples)).OfType<DustRise>().ToList();
        var bad = rises.Where(r => r.RiseC >= DustWatch.RiseLine).ToList();
        string text;
        if (bad.Count > 0)
            text = string.Join(" ", bad.Select(r => $"Your {InSentence(r.Group)} runs {Delta(r.RiseC)} warmer at rest than a few weeks ago ({Temperature.Format(r.BeforeC, _settings.Unit)} then, {Temperature.Format(r.NowC, _settings.Unit)} now).")) + " Dust is the most common cause.";
        else if (rises.Count > 0)
            text = "No slow rise. At rest, your parts run as cool as a few weeks ago.";
        else
            text = $"I am still learning your calm temperatures: {_dust.CalmDayCount(DustSamples)} of about 25 days. I need about 10 calm minutes on each day.";
        var line = Views.Text(text, 13, bad.Count > 0 ? "TextBrush" : "MutedBrush");
        if (bad.Count > 0) line.Foreground = Views.Res("WarmBrush");
        body.Children.Add(line);

        if (bad.Count > 0 || _dust.TimedDue(DateTime.Now))
        {
            var steps = new[]
            {
                "Shut down the PC and pull the power cable.",
                "Blow the dust out of the filters, fans and heat sinks with compressed air. Hold each fan still while you blow.",
                "Clean the graphics card fans the same way.",
                "Start the PC and look here again in a few days. If the temps stay high, new thermal paste can help.",
            };
            for (var i = 0; i < steps.Length; i++)
            {
                var step = Views.Text($"{i + 1}. {steps[i]}", 13);
                step.Margin = new Thickness(0, 4, 0, 0);
                body.Children.Add(step);
            }
        }

        var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        var cleaned = new Button { Content = "I cleaned it", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8), ToolTip = "Starts a new compare from today, and starts the 90-day timer again." };
        cleaned.Click += (_, _) =>
        {
            _dust.MarkCleaned(DateTime.Now); LocalStore.SaveDust(_dust);
            AwardOne("clean");
            MessageDialog.Show(this, "Saved", "Good work, partner. I start a new compare from today. Your old dust notes no longer count.");
            RenderSelected();
        };
        buttons.Children.Add(cleaned);
        var snooze = new Button { Content = "Remind me in 2 weeks", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8), ToolTip = "I say nothing about dust for 14 days." };
        snooze.Click += (_, _) =>
        {
            _dust.Snooze(DateTime.Now); LocalStore.SaveDust(_dust);
            MessageDialog.Show(this, "Saved", "I keep quiet about dust for 2 weeks.");
        };
        buttons.Children.Add(snooze);
        var timer = new Button
        {
            Content = _dust.TimedReminder ? "Turn the 90-day reminder off" : "Turn the 90-day reminder on",
            Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0, 0, 8, 8),
            ToolTip = "Every 90 days I remind you to clean the dust, even with no rise. On by default.",
        };
        timer.Click += (_, _) => { _dust.TimedReminder = !_dust.TimedReminder; LocalStore.SaveDust(_dust); RenderSelected(); };
        buttons.Children.Add(timer);
        body.Children.Add(buttons);

        var card = Views.Card(body);
        card.ToolTip = "Each day I keep the average temperature of the CPU and the Graphics Card while they are calm (load under 20 %). "
                       + "I compare the last 7 calm days with 7 calm days at least 3 weeks earlier. A rise of 5 °C (9 °F) or more is a sign of dust. "
                       + "A hot summer day can also add a few degrees. Everything stays on this PC.";
        return card;
    }
}

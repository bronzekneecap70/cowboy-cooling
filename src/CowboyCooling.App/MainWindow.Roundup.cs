using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.History;

namespace CowboyCooling.App;

/// <summary>
/// Daily Roundup (roadmap part 1): one short note per day. At the first start of a day Deputy tells the user
/// about the last day, the Dashboard shows a small card, and History > Daily Roundups keeps 30 days.
/// Everything comes from data on this PC and is never sent.
/// </summary>
public partial class MainWindow
{
    /// <summary>The roundup shown on the Dashboard today (null: none, or the user turned it off).</summary>
    private DailyRoundup? _todayRoundup;

    private void CheckRoundup()
    {
        if (ComingSoon.On) return;
        var now = DateTime.Now;
        // A game that still runs at midnight counts too.
        var rodeos = _rodeo.Running && _rodeo.Game is { } game
            ? _rodeos.Append(new RodeoReport(game, _rodeo.Start, now, new())).ToList()
            : _rodeos;
        var roundup = _roundups.ForToday(now, _hist, rodeos);
        // Picture mode on a first day: show today's values, so the test pictures show the card and the bubble.
        if (ShotsMode && roundup is null) roundup = _roundups.Build(now.Date, _hist, rodeos);
        // In picture mode nothing is saved, so the real start that follows still says the roundup.
        if (!ShotsMode) LocalStore.SaveRoundups(_roundups);
        if (roundup is null || !_settings.DailyRoundup) return;
        _todayRoundup = roundup;
        Log.Info($"Daily Roundup for {RoundupBook.DayKey(roundup.Date)}: {roundup.Groups.Count} groups, {roundup.HotAlerts + roundup.DangerAlerts} alerts");
        Corner.Say(RoundupSpeech(roundup, now));
        RenderSelected();
    }

    private static string DayName(DateTime day, DateTime now) =>
        day == now.Date ? "Today" : day == now.Date.AddDays(-1) ? "Yesterday" : day.ToString("dddd d MMMM", CultureInfo.CurrentCulture);

    private string RoundupSpeech(DailyRoundup r, DateTime now)
    {
        var day = DayName(r.Date, now);
        var head = day switch
        {
            "Yesterday" => "Here is yesterday's roundup, partner.",
            "Today" => "Here is today's roundup so far, partner.",
            _ => $"Here is the roundup for {day}, partner.",
        };
        var temps = "Highest: " + string.Join(", ", r.Groups.Select(g => $"{g.Name} {Temperature.Format(g.MaxC, _settings.Unit)}")) + ".";
        var close = r.DangerAlerts > 0 ? "Keep an eye on the fans today." : r.HotAlerts > 0 ? "A warm day on the trail." : "Cool as a cactus.";
        return $"{head} {temps} {AlertsLine(r)} {GameLine(r)} {close}";
    }

    private static string AlertsLine(DailyRoundup r)
    {
        if (r.HotAlerts + r.DangerAlerts == 0) return "No Hot or Danger alerts.";
        var parts = new List<string>();
        if (r.HotAlerts > 0) parts.Add($"{r.HotAlerts} Hot alert{(r.HotAlerts == 1 ? "" : "s")}");
        if (r.DangerAlerts > 0) parts.Add($"{r.DangerAlerts} Danger alert{(r.DangerAlerts == 1 ? "" : "s")}");
        return string.Join(" and ", parts) + ".";
    }

    private static string GameLine(DailyRoundup r) =>
        r.GameTime < TimeSpan.FromMinutes(1) ? "No game time." : $"Game time: {GameTime(r.GameTime)}.";

    private static string GameTime(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min" : $"{t.Minutes} min";

    /// <summary>One roundup as a card: the day, the highest temperature per group, alerts and game time.</summary>
    private Border RoundupCard(DailyRoundup r, bool small)
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text(small ? "Daily Roundup · " + DayName(r.Date, DateTime.Now) : DayName(r.Date, DateTime.Now) + (r.Date == DateTime.Now.Date.AddDays(-1) ? r.Date.ToString(" · d MMMM", CultureInfo.CurrentCulture) : ""),
            small ? 15 : 16, "SandBrush", true));
        foreach (var g in r.Groups)
            body.Children.Add(Views.Text($"{g.Name}: highest {Temperature.Format(g.MaxC, _settings.Unit)}", 13));
        var alerts = Views.Text(AlertsLine(r), 13);
        if (r.DangerAlerts > 0) alerts.Foreground = Views.Res("DangerBrush");
        else if (r.HotAlerts > 0) alerts.Foreground = Views.Res("HotBrush");
        body.Children.Add(alerts);
        body.Children.Add(Views.Text(GameLine(r), 13, "MutedBrush"));
        var card = Views.Card(body);
        card.Margin = new Thickness(0, 0, 12, 12);
        card.ToolTip = "The highest temperature of each group on that day, the number of Hot and Danger alerts, and the time that games ran (Rodeo Mode). "
                       + "I count only the time this program ran. The roundups stay on this PC and are never sent.";
        return card;
    }

    private UIElement RoundupList()
    {
        if (_roundups.Days.Count == 0)
            return Views.Note("No roundups yet. Tomorrow, at the first start of the day, I write the first one. Roundups stay on this PC for 30 days.");
        var panel = new StackPanel();
        panel.Children.Add(Views.Note("One roundup for each day the program ran, for the last 30 days.",
            "The highest temperature of the CPU, the Graphics Card and the drives on that day, the number of Hot and Danger alerts, and the game time from Rodeo Mode. Everything stays on this PC."));
        foreach (var r in _roundups.Days) panel.Children.Add(RoundupCard(r, false));
        return panel;
    }
}

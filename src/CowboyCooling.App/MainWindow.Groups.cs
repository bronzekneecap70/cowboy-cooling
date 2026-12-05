using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.Alerts;
using CowboyCooling.Core.Sensors;

namespace CowboyCooling.App;

/// <summary>One line of the main parts list: the part, its warning lines, its level and its history key.</summary>
public readonly record struct MainEntry(MainPart Part, PartLines Lines, AlertLevel Level, string Key);

/// <summary>
/// A group on the Dashboard and the Watch strip (owner 2026-12-01): CPU (with the graphics in the CPU),
/// Graphics Card (with its hot spot and memory) and Storage (all drives, by letter). Closed, a group shows only
/// its main value (Storage: only the status). Open, its other parts list under it.
/// </summary>
public sealed record PartGroup(string Id, string Title, MainEntry? Head, IReadOnlyList<MainEntry> More)
{
    public AlertLevel Level => (Head is { } h ? More.Append(h) : More).Select(e => e.Level).DefaultIfEmpty(AlertLevel.Ok).Max();
}

public partial class MainWindow
{
    /// <summary>Puts the main parts into groups, in a fixed order: CPU, Graphics Card(s), Storage, then the rest.</summary>
    private List<PartGroup> Groups()
    {
        var entries = _main.Select(m => new MainEntry(m.Part, m.Lines, m.Level, m.Key)).ToList();
        var used = new HashSet<string>();
        var groups = new List<PartGroup>();

        var builtIn = entries.Where(e => e.Part.Kind == "gpu" && MainParts.IsBuiltInGraphics(e.Part.PartName)).ToList();
        foreach (var cpu in entries.Where(e => e.Part.Kind == "cpu"))
        {
            groups.Add(new PartGroup("cpu:" + cpu.Part.PartId, "CPU", cpu, builtIn));
            used.Add(cpu.Key);
            used.UnionWith(builtIn.Select(e => e.Key));
        }

        foreach (var gpu in entries.Where(e => e.Part.Kind == "gpu" && !used.Contains(e.Key)))
        {
            // The hot spot and memory entries carry the sensor id ("/gpu-nvidia/0/temperature/2"), which starts with the card's id.
            var more = entries.Where(e => e.Part.Kind is "gpuHotSpot" or "gpuMemory"
                                          && (e.Part.PartId == gpu.Part.PartId || e.Part.PartId.StartsWith(gpu.Part.PartId + "/", StringComparison.Ordinal))).ToList();
            groups.Add(new PartGroup("gpu:" + gpu.Part.PartId, "Graphics Card", gpu, more));
            used.Add(gpu.Key);
            used.UnionWith(more.Select(e => e.Key));
        }

        var drives = entries.Where(e => e.Part.Kind is "nvme" or "hdd")
            .OrderBy(e => DriveLetters.ForPart(e.Part.PartId) ?? "~" + e.Part.PartName, StringComparer.OrdinalIgnoreCase).ToList();
        if (drives.Count > 0)
        {
            groups.Add(new PartGroup("storage", "Storage", null, drives));
            used.UnionWith(drives.Select(e => e.Key));
        }

        foreach (var rest in entries.Where(e => !used.Contains(e.Key)))
            groups.Add(new PartGroup("part:" + rest.Key, Label(rest.Part), rest, Array.Empty<MainEntry>()));
        return groups;
    }

    /// <summary>The maker publishes an exact limit only for the CPU and the graphics chip of a graphics card.</summary>
    private static bool HasMakerLimit(MainPart p) => p.Kind == "cpu" || p.Kind == "gpu" && !MainParts.IsBuiltInGraphics(p.PartName);

    private UIElement Overview()
    {
        if (_main.Count == 0) return Waiting();
        var tall = IsTall;
        Panel wrap = tall ? new StackPanel() : new WrapPanel();
        var cards = new List<Border>();
        foreach (var group in Groups())
        {
            // A column: the group card, and under it the parts that open from it.
            var column = new StackPanel { Width = tall ? double.NaN : 270, VerticalAlignment = VerticalAlignment.Top };
            var open = _settings.OpenGroups.Contains(group.Id);
            column.Children.Add(GroupCard(group, open));
            cards.Add((Border)column.Children[^1]);
            if (open)
                foreach (var e in group.More)
                {
                    var card = Views.Card(PartBody(e));
                    card.Margin = new Thickness(0, 0, 12, 12);
                    column.Children.Add(card);
                    cards.Add(card);
                }
            wrap.Children.Add(column);
        }
        MatchHeights(cards);
        if (_todayRoundup is { } roundup && _settings.DailyRoundup)
        {
            var yesterday = RoundupCard(roundup, true);
            if (!tall) yesterday.Width = 282 * 2 - 12; // two card columns wide
            yesterday.HorizontalAlignment = tall ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
            var withRoundup = new StackPanel();
            withRoundup.Children.Add(wrap);
            withRoundup.Children.Add(yesterday);
            wrap = withRoundup;
        }
        if (_main.Any(m => m.Lines.Source == LimitSource.GeneralEstimate && HasMakerLimit(m.Part)))
        {
            var panel = new StackPanel();
            panel.Children.Add(wrap);
            panel.Children.Add(Views.Note(Network.CanUse ? "Some parts have no exact limit in my list yet." : "Some lines are a general estimate. Go Online for the exact limit of your part.",
                "A general estimate is a safe line for that type of part. Online, I download one parts list and look up your parts on this PC. I never send your hardware names. The list has only values from the makers' own spec pages."));
            return panel;
        }
        return wrap;
    }

    private double _cardHeight;

    /// <summary>Every Dashboard card gets the height of the tallest one (owner 2026-12-01: matching sizes).</summary>
    private void MatchHeights(List<Border> cards)
    {
        foreach (var c in cards) c.MinHeight = _cardHeight;
        if (cards.Count == 0) return;
        cards[0].Loaded += (_, _) =>
        {
            foreach (var c in cards) c.MinHeight = 0;
            foreach (var c in cards) c.UpdateLayout();
            var tallest = cards.Max(c => c.ActualHeight);
            if (Math.Abs(tallest - _cardHeight) > 0.5) _cardHeight = tallest;
            foreach (var c in cards) c.MinHeight = _cardHeight;
        };
    }

    /// <summary>The card of a group. A click on it opens or closes the group (when it has more parts).</summary>
    private Border GroupCard(PartGroup group, bool open)
    {
        var body = new StackPanel();
        var header = new DockPanel();
        if (group.More.Count > 0)
        {
            var count = group.More.Count;
            var what = group.Id == "storage" ? (count == 1 ? "drive" : "drives") : "more";
            var toggle = Views.Text(open ? "▾ Hide" : $"▸ {count} {what}", 12, "AccentBrush", true);
            toggle.TextWrapping = TextWrapping.NoWrap;
            toggle.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(toggle, Dock.Right);
            header.Children.Add(toggle);
        }
        header.Children.Add(Views.Text(group.Head is { } h ? Label(h.Part) : group.Title, 16, "SandBrush", true));
        body.Children.Add(header);

        if (group.Head is { } head) AddPartValues(body, head);
        else
        {
            // Storage: status only.
            var level = group.Level;
            var status = Views.Text($"{Views.LevelIcon(level)} {AlertLevelText.Word(level)}", 30, "TextBrush", true);
            status.Foreground = Views.LevelBrush(level);
            body.Children.Add(status);
            var hottest = group.More.Where(e => e.Part.TempC is not null).OrderByDescending(e => e.Part.TempC).FirstOrDefault();
            var letters = string.Join("  ", group.More.Select(e => DriveLetters.ForPart(e.Part.PartId) ?? Label(e.Part)));
            body.Children.Add(Views.Text(letters, 13));
            if (hottest.Part is not null)
                body.Children.Add(Views.Text($"Hottest: {Label(hottest.Part)} {Temperature.Format(hottest.Part.TempC!.Value, _settings.Unit)}", 12, "MutedBrush"));
        }

        var card = Views.Card(body);
        card.Margin = new Thickness(0, 0, 12, 12);
        if (group.More.Count > 0)
        {
            card.Cursor = Cursors.Hand;
            card.ToolTip = open ? "Click to close." : group.Id == "storage" ? "Click to show every drive." : $"Click to show {string.Join(" and ", group.More.Select(e => InSentence(Label(e.Part))))}.";
            card.MouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject d && FindParent<Button>(d) is not null) return; // the ⓘ button has its own click
                if (!_settings.OpenGroups.Remove(group.Id)) _settings.OpenGroups.Add(group.Id);
                _settings.Save();
                RenderSelected();
            };
        }
        return card;
    }

    private static T? FindParent<T>(DependencyObject d) where T : DependencyObject
    {
        for (var x = d; x is not null; x = System.Windows.Media.VisualTreeHelper.GetParent(x) ?? LogicalTreeHelper.GetParent(x))
            if (x is T t) return t;
        return null;
    }

    /// <summary>The body of one part card (name, model, temperature, tags, sparkline, lines).</summary>
    private StackPanel PartBody(MainEntry e)
    {
        var body = new StackPanel();
        body.Children.Add(Views.Text(Label(e.Part), 16, "SandBrush", true));
        AddPartValues(body, e);
        return body;
    }

    private void AddPartValues(StackPanel body, MainEntry e)
    {
        var (p, lines, level, key) = (e.Part, e.Lines, e.Level, e.Key);
        body.Children.Add(Views.Text(p.PartName, 12, "MutedBrush"));
        if (p.TempC is { } t)
        {
            body.Children.Add(Views.Text(Temperature.Format(t, _settings.Unit), 36, "TextBrush", true));
            var tags = new WrapPanel();
            tags.Children.Add(Views.LevelTag(level));
            tags.Children.Add(Views.SourceTag(lines.Source, lines.Source == LimitSource.GeneralEstimate && !HasMakerLimit(p)
                ? "The maker publishes no temperature limit for this sensor, so I use a safe general range for it. Going Online does not change this one."
                : null));
            if (p.LoadPercent is { } load)
                tags.Children.Add(Views.Tag($"Load {load:0} %", Views.Res("InputBrush"), Views.Res("TextBrush"), "How busy the part is now. A hot part at high load is often normal; a hot part at low load is a warning sign."));
            body.Children.Add(tags);
            if (_history.TryGetValue(key, out var h)) body.Children.Add(Views.Spark(h, Views.LevelBrush(level)));
            body.Children.Add(Views.Text($"Warm {Temperature.Format(lines.Lines.Warm, _settings.Unit)} · Hot {Temperature.Format(lines.Lines.Hot, _settings.Unit)} · Danger {Temperature.Format(lines.Lines.Danger, _settings.Unit)}", 11, "MutedBrush"));
            return;
        }
        body.Children.Add(Views.Text("–", 36, "MutedBrush", true));
        if (p.Kind == "cpu" && (!SensorService.HasPawnIo || !SensorService.IsAdmin || !_pawnIoAtStart))
        {
            var line = new DockPanel();
            var info = Views.InfoButton("Why is there no CPU temperature? Click for the fix.");
            info.Click += (_, _) => ExplainCpuTemp();
            DockPanel.SetDock(info, Dock.Right);
            line.Children.Add(info);
            line.Children.Add(Views.Text("No CPU temperature yet. Click ⓘ for the fix.", 12, "MutedBrush"));
            body.Children.Add(line);
        }
        else body.Children.Add(Views.Text(p.Kind == "cpu"
            ? "Your CPU does not report a temperature to me. Open the log (gear > Report and Request) and send it with a bug report."
            : "This part does not report a temperature.", 12, "MutedBrush"));
    }
}

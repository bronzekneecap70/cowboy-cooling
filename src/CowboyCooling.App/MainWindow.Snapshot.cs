using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using CowboyCooling.App.Services;
using CowboyCooling.Core;
using CowboyCooling.Core.History;
using ValueType = CowboyCooling.Core.Sensors.ValueType;

namespace CowboyCooling.App;

/// <summary>
/// Before-and-after snapshot (roadmap part 3): one minute of temperatures and fan speeds at rest, saved on this
/// PC, so the user can compare before and after cleaning, new fans or new paste. No load is started.
/// </summary>
public partial class MainWindow
{
    private readonly List<Snapshot> _snapshots = LocalStore.LoadSnapshots();
    private SnapshotRecorder? _snapRec;
    private string _snapName = "";
    private int _snapBefore = -1, _snapAfter = -1;

    /// <summary>Feeds the running snapshot on each tick, and saves it after one minute.</summary>
    private void FeedSnapshot(DateTime now)
    {
        if (_snapRec is null) return;
        foreach (var m in _main)
            if (m.Part.TempC is { } t) _snapRec.AddTemp(Label(m.Part), t);
        foreach (var r in _readings.Where(r => r.Type == ValueType.Fan && r.Value is > 0))
            _snapRec.AddFan(r.Part == CowboyCooling.Core.Sensors.PartType.Gpu ? "Graphics Card " + r.Name.ToLowerInvariant() : r.Name, r.Value!.Value);
        if (!_snapRec.Done(now)) return;

        var snap = _snapRec.Make(_snapName);
        _snapRec = null;
        _snapshots.Insert(0, snap);
        if (_snapshots.Count > SnapshotRecorder.Keep) _snapshots.RemoveRange(SnapshotRecorder.Keep, _snapshots.Count - SnapshotRecorder.Keep);
        if (!ShotsMode) LocalStore.SaveSnapshots(_snapshots);
        _snapBefore = _snapshots.Count > 1 ? 1 : -1; _snapAfter = 0;
        if (_snapshots.Any(x => x.Name == "Before") && _snapshots.Any(x => x.Name == "After") && !ShotsMode) AwardOne("photo");
        Log.Info($"Snapshot saved: {snap.Parts.Count} parts, {snap.Fans.Count} fans");
        Corner.Say(_snapshots.Count > 1 ? "Snapshot saved, partner. Look at History > Snapshots to compare." : "Snapshot saved, partner. Take the next one after the change.");
        // The tick does not redraw the Snapshots page while no snapshot runs, so show the result now.
        if (SubTabs.SelectedItem is TabItem { Tag: SubPage { Name: "Snapshots" } }) RenderSelected();
    }

    private void StartSnapshot(string name)
    {
        _snapName = name;
        _snapRec = new SnapshotRecorder(DateTime.Now);
        Corner.Say("I am taking notes for one minute. Let the PC rest, partner.");
        RenderSelected();
    }

    private static string SnapTitle(Snapshot s) => $"{s.Name} · {s.Taken.ToString("d MMM yyyy, t", CultureInfo.CurrentCulture)}";

    private UIElement Snapshots()
    {
        var panel = new StackPanel();
        panel.Children.Add(Views.Note("Take a snapshot before you clean the PC or change fans or paste. Take one after. Then compare.",
            "A snapshot records the temperatures and fan speeds for one minute while the PC rests. Close games and heavy programs first. "
            + "I start no load and change nothing. I keep the last 10 snapshots on this PC."));

        // Take a snapshot.
        var take = new StackPanel();
        take.Children.Add(Views.Text("Take a Snapshot", 16, "SandBrush", true));
        if (_snapRec is { } rec)
        {
            var left = Math.Max(0, (int)Math.Ceiling((SnapshotRecorder.Length - (DateTime.Now - rec.Started)).TotalSeconds));
            take.Children.Add(Views.Text($"Taking the \"{_snapName}\" snapshot: {left} seconds left. Let the PC rest.", 13));
            var track = new Border { Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 8, 0, 0), Background = Views.Res("InputBrush") };
            var fill = new Border { CornerRadius = new CornerRadius(4), Background = Views.Res("AccentBrush"), HorizontalAlignment = HorizontalAlignment.Left };
            track.Child = fill;
            track.SizeChanged += (_, _) => fill.Width = track.ActualWidth * rec.Progress(DateTime.Now);
            take.Children.Add(track);
        }
        else
        {
            take.Children.Add(Views.Text("Close games and heavy programs. The snapshot takes one minute.", 13, "MutedBrush"));
            var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            foreach (var (name, tip) in new[] { ("Before", "Take this one before the change."), ("After", "Take this one after the change, with the PC at rest again.") })
            {
                var b = new Button { Content = $"Take a \"{name}\" snapshot", Style = (Style)FindResource(name == "Before" ? "GhostButton" : "MainButton"), Margin = new Thickness(0, 0, 8, 8), ToolTip = tip };
                b.Click += (_, _) => StartSnapshot(name);
                buttons.Children.Add(b);
            }
            take.Children.Add(buttons);
        }
        panel.Children.Add(Views.Card(take));

        if (_snapshots.Count == 0) return panel;

        // Compare two snapshots.
        if (_snapAfter < 0 || _snapAfter >= _snapshots.Count) _snapAfter = 0;
        if (_snapBefore < 0 || _snapBefore >= _snapshots.Count) _snapBefore = _snapshots.Count > 1 ? 1 : 0;
        var cmp = new StackPanel();
        cmp.Children.Add(Views.Text("Compare", 16, "SandBrush", true));
        cmp.Children.Add(Views.Text($"Before: {SnapTitle(_snapshots[_snapBefore])}", 13, "MutedBrush"));
        var afterLine = Views.Text($"After: {SnapTitle(_snapshots[_snapAfter])}", 13, "MutedBrush");
        afterLine.Margin = new Thickness(0, 0, 0, 8);
        cmp.Children.Add(afterLine);
        cmp.Children.Add(CompareGrid(SnapshotRecorder.Compare(_snapshots[_snapBefore], _snapshots[_snapAfter])));
        var compareCard = Views.Card(cmp);
        compareCard.ToolTip = "Average values over the minute of each snapshot. Green: cooler or quieter after the change. A difference of 1 or 2 degrees is normal (room temperature).";
        panel.Children.Add(compareCard);

        // Saved snapshots.
        var list = new StackPanel();
        list.Children.Add(Views.Text("Saved Snapshots", 16, "SandBrush", true));
        foreach (var s in _snapshots.ToList())
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var del = new Button { Content = "Delete", Style = (Style)FindResource("GhostButton"), Padding = new Thickness(10, 2, 10, 3), ToolTip = "Delete this snapshot." };
            del.Click += (_, _) =>
            {
                if (!MessageDialog.Ask(this, "Delete snapshot?", $"Delete the snapshot \"{SnapTitle(s)}\"? You cannot undo this.", "Delete", "Cancel")) return;
                _snapshots.Remove(s); LocalStore.SaveSnapshots(_snapshots);
                _snapBefore = _snapAfter = -1;
                MessageDialog.Show(this, "Deleted", "The snapshot is deleted.");
                RenderSelected();
            };
            var index = _snapshots.IndexOf(s);
            var pick = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(pick, Dock.Right);
            foreach (var (word, isBefore) in new[] { ("Before", true), ("After", false) })
            {
                var chosen = (isBefore ? _snapBefore : _snapAfter) == index;
                var b = new Button
                {
                    Content = chosen ? $"✓ {word}" : $"Use as {word}",
                    Style = (Style)FindResource(chosen ? "MainButton" : "GhostButton"),
                    Padding = new Thickness(10, 2, 10, 3), Margin = new Thickness(6, 0, 0, 0),
                    ToolTip = $"Compare this snapshot as the \"{word}\" one.",
                };
                b.Click += (_, _) => { if (isBefore) _snapBefore = index; else _snapAfter = index; RenderSelected(); };
                pick.Children.Add(b);
            }
            del.Margin = new Thickness(6, 0, 0, 0);
            pick.Children.Add(del);
            row.Children.Add(pick);
            var t = Views.Text(SnapTitle(s) + $" · {s.Parts.Count} parts, {s.Fans.Count} fans", 13);
            t.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(t);
            list.Children.Add(row);
        }
        panel.Children.Add(Views.Card(list));
        return panel;
    }

    private UIElement CompareGrid(List<SnapRow> rows)
    {
        var grid = new Grid();
        foreach (var w in new[] { 2.2, 1, 1, 1.2 }) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
        void Cell(int r, int c, string text, string brush = "TextBrush", bool bold = false)
        {
            var tb = Views.Text(text, 13, brush, bold);
            tb.Margin = new Thickness(0, 3, 8, 3);
            Grid.SetRow(tb, r); Grid.SetColumn(tb, c);
            grid.Children.Add(tb);
        }
        grid.RowDefinitions.Add(new RowDefinition());
        Cell(0, 0, "Part", "MutedBrush", true); Cell(0, 1, "Before", "MutedBrush", true); Cell(0, 2, "After", "MutedBrush", true); Cell(0, 3, "Change", "MutedBrush", true);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            grid.RowDefinitions.Add(new RowDefinition());
            string V(double? v) => v is null ? "–" : row.IsFan ? $"{v:0} RPM" : Temperature.Format(v.Value, _settings.Unit);
            Cell(i + 1, 0, row.Label);
            Cell(i + 1, 1, V(row.Before));
            Cell(i + 1, 2, V(row.After));
            if (row.Change is { } ch)
            {
                var text = row.IsFan ? $"{(ch > 0 ? "+" : "")}{ch:0} RPM" : (ch > 0 ? "+" : ch < 0 ? "−" : "") + Delta(Math.Abs(ch));
                var brush = row.IsFan ? "MutedBrush" : ch <= -1 ? "OkBrush" : ch >= 2 ? "WarmBrush" : "TextBrush";
                Cell(i + 1, 3, text, brush, true);
            }
            else Cell(i + 1, 3, "–", "MutedBrush");
        }
        return grid;
    }
}

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CowboyCooling.App.Controls;
using CowboyCooling.App.Services;
using CowboyCooling.Core.History;

namespace CowboyCooling.App;

/// <summary>Sheriff badges (roadmap part 6): ten pixel badges for good habits, on Dashboard > Sheriff Badges.</summary>
public partial class MainWindow
{
    private readonly BadgeBook _badges = LocalStore.LoadBadges();

    /// <summary>Gives badges and lets Deputy announce them (after any bubble that is showing now).</summary>
    private void Award(IEnumerable<string> ids)
    {
        var news = ids.ToList();
        if (news.Count == 0) return;
        if (!ShotsMode) LocalStore.SaveBadges(_badges);
        var names = news.Select(id => BadgeBook.Get(id).Name).ToList();
        Log.Info("Badges earned: " + string.Join(", ", news));
        var text = names.Count == 1
            ? $"Well done, partner. You earned the {names[0]} badge. See it in Dashboard > Sheriff Badges."
            : $"Well done, partner. You earned {names.Count} badges: {string.Join(" and ", names)}. See them in Dashboard > Sheriff Badges.";
        var later = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        later.Tick += (_, _) => { later.Stop(); Corner.Say(text); };
        later.Start();
        RenderSelected();
    }

    private void AwardOne(string id) { if (_badges.Award(id, DateTime.Now)) Award(new[] { id }); }

    /// <summary>At start and at midnight: First Ride and the day badges.</summary>
    private void BadgeDay()
    {
        var now = DateTime.Now;
        var news = new List<string>();
        if (_badges.Award("ride", now)) news.Add("ride");
        news.AddRange(_badges.SeeDay(now));
        if (news.Count == 0 && !ShotsMode) LocalStore.SaveBadges(_badges);
        Award(news);
    }

    private UIElement SheriffBadges()
    {
        var panel = new StackPanel();
        panel.Children.Add(Views.Note($"{_badges.Earned.Count} of {BadgeBook.All.Length} badges earned.",
            "Badges are just for fun. Each one is for a good habit that keeps your PC cool. They stay on this PC."));
        var wrap = new WrapPanel();
        foreach (var b in BadgeBook.All)
        {
            var earned = _badges.Earned.TryGetValue(b.Id, out var at);
            var body = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            body.Children.Add(new PixelSprite { Frame = earned ? "badge_" + b.Id : "badge_locked", Scale = 4, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 8) });
            var name = Views.Text(b.Name, 15, earned ? "SandBrush" : "MutedBrush", true);
            name.TextAlignment = TextAlignment.Center;
            body.Children.Add(name);
            var soon = ComingSoon.On && b.Id is "rodeo" or "marathon" or "ice" or "clean";
            var line = Views.Text(earned ? "Earned " + at.ToString("d MMM yyyy", CultureInfo.CurrentCulture) : soon ? "Coming soon (next update)." : b.How, 12, "MutedBrush");
            line.TextAlignment = TextAlignment.Center;
            body.Children.Add(line);
            var card = Views.Card(body, 160);
            card.Margin = new Thickness(0, 0, 12, 12);
            card.ToolTip = (earned ? "Earned. " : "Not earned yet. ") + "How to earn it: " + b.How;
            wrap.Children.Add(card);
        }
        panel.Children.Add(wrap);
        MatchHeights(wrap.Children.OfType<Border>().ToList());
        return panel;
    }
}

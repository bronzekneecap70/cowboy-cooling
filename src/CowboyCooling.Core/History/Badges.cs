namespace CowboyCooling.Core.History;

/// <summary>One Sheriff badge: its id (also the art frame "badge_&lt;id&gt;"), name and how to earn it.</summary>
public sealed record Badge(string Id, string Name, string How);

/// <summary>
/// Sheriff badges (roadmap part 6): small pixel badges for good habits. Earned badges and the days of use stay
/// on this PC. Nothing is sent.
/// </summary>
public sealed class BadgeBook
{
    public static readonly Badge[] All =
    {
        new("ride", "First Ride", "Start Cowboy Cooling for the first time."),
        new("rodeo", "First Rodeo", "Play a game while Rodeo Mode is on."),
        new("week", "Cool Week", "Use the PC on 7 days with no Danger alert."),
        new("month", "Cool Month", "Use the PC on 30 days with no Danger alert."),
        new("night", "Night Watch", "Open the Watch Strip."),
        new("clean", "Clean Trail", "Clean the dust and click \"I cleaned it\" in the Dust Check."),
        new("photo", "Photo Finish", "Take a Before and an After snapshot."),
        new("marathon", "Marathon Rider", "Play one game for 3 hours or more."),
        new("ice", "Ice Cold Rodeo", "Play a game for 30 minutes or more with no part Hot."),
        new("boss", "Trail Boss", "Use Cowboy Cooling on 30 different days."),
    };

    public Dictionary<string, DateTime> Earned { get; init; } = new();
    /// <summary>Days ("yyyy-MM-dd") the program ran. Only the count and the days after the last Danger matter.</summary>
    public SortedSet<string> DaysSeen { get; init; } = new(StringComparer.Ordinal);
    public DateTime? LastDanger { get; set; }

    public static Badge Get(string id) => All.First(b => b.Id == id);

    /// <summary>Gives a badge. True only the first time.</summary>
    public bool Award(string id, DateTime now)
    {
        if (Earned.ContainsKey(id) || All.All(b => b.Id != id)) return false;
        Earned[id] = now;
        return true;
    }

    public void Danger(DateTime now) => LastDanger = now;

    /// <summary>Notes today as a day of use and returns the day badges earned by it.</summary>
    public List<string> SeeDay(DateTime now)
    {
        DaysSeen.Add(RoundupBook.DayKey(now));
        var news = new List<string>();
        var since = LastDanger is { } d ? RoundupBook.DayKey(d) : "";
        var calm = DaysSeen.Count(day => string.CompareOrdinal(day, since) > 0);
        if (calm >= 7 && Award("week", now)) news.Add("week");
        if (calm >= 30 && Award("month", now)) news.Add("month");
        if (DaysSeen.Count >= 30 && Award("boss", now)) news.Add("boss");
        return news;
    }

    /// <summary>The badges a finished game session earns.</summary>
    public List<string> AfterRodeo(RodeoReport r, DateTime now)
    {
        var news = new List<string>();
        if (Award("rodeo", now)) news.Add("rodeo");
        if (r.Length >= TimeSpan.FromHours(3) && Award("marathon", now)) news.Add("marathon");
        if (r.Length >= TimeSpan.FromMinutes(30) && r.Parts.All(p => p.HotSeconds == 0) && Award("ice", now)) news.Add("ice");
        return news;
    }
}

namespace CowboyCooling.Core;

/// <summary>
/// What Deputy Degrees says. He speaks in the first person ("I"), never about himself as "Deputy" (owner rule 2026-11-30).
/// The pixel font shows all text in capital letters.
/// </summary>
public static class DeputyQuotes
{
    public const string Catchphrase = "Keep it cool, partner.";
    public const string SecondCatchphrase = "Cool as a cactus.";

    /// <summary>Idle sayings: one new saying every 30 to 60 seconds, and a new one on each tab.</summary>
    public static readonly IReadOnlyList<string> Idle = new[]
    {
        Catchphrase,
        SecondCatchphrase,
        "This rig ain't big enough for the both of us, heat.",
        "Hold your horsepower.",
        "Giddy-up, gigahertz.",
        "Howdy, hardware.",
        "No hot-heads in this town.",
        "Fans spinnin', temps grinnin'.",
        "High noon? More like high cool.",
        "Dust is the real outlaw around here.",
        "Thermal paste: finest grub in the West.",
        "That graphics card is one cool customer.",
        "I never sweat the small stuff. Only the CPU.",
        "Yee-haw. Zero throttle.",
        "Saddle up, the sensors are ready.",
        "This town has a fan club. I counted them all.",
        "A cool rig is a happy rig.",
        "It's a dry heat... still too hot.",
        "Whoa there, hot shot.",
        "Chilly Filly says neigh to heat.",
        "I have herd enough about hot CPUs.",
        "Don't get your cables in a tangle.",
        "This SSD is faster than a roadrunner.",
        "I keep one eye on the temps and one on the horizon.",
        "RAM so fast, it left tumbleweeds.",
    };

    /// <summary>A new tab: Deputy says what the tab is for.</summary>
    public static string ForTab(string tab) => tab switch
    {
        "Dashboard" => "I watch the whole town from here, partner.",
        "My parts" => "I round up every part in the stable.",
        "All sensors" => "Every number in the ledger. I read them all.",
        "Alerts" => "Hot parts get a wanted poster. I keep them here.",
        "History" => "The trail log. I write down where the heat went.",
        "Drive health" => "Doc's office. I check your drives here.",
        "Settings" => "The general store. Pick your warning lines here.",
        _ => Catchphrase,
    };

    /// <summary>Next idle saying, never the same one twice in a row.</summary>
    public static string NextIdle(Random random, string? last)
    {
        string next;
        do next = Idle[random.Next(Idle.Count)];
        while (Idle.Count > 1 && next == last);
        return next;
    }
}

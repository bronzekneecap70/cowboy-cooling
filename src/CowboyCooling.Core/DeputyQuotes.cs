namespace CowboyCooling.Core;

/// <summary>
/// What Deputy Degrees says. He ALWAYS speaks in the third person ("DEPUTY ..."), never "I" or "me".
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
        "Deputy never sweats the small stuff. Only the CPU.",
        "Yee-haw. Zero throttle.",
        "Saddle up, the sensors are ready.",
        "This town has a fan club. Deputy counted them all.",
        "A cool rig is a happy rig.",
        "It's a dry heat... still too hot.",
        "Whoa there, hot shot.",
        "Chilly Filly says neigh to heat.",
        "Deputy has herd enough about hot CPUs.",
        "Don't get your cables in a tangle.",
        "This SSD is faster than a roadrunner.",
        "Deputy keeps one eye on the temps and one on the horizon.",
        "RAM so fast, it left tumbleweeds.",
    };

    /// <summary>A new tab: Deputy says what the tab is for.</summary>
    public static string ForTab(string tab) => tab switch
    {
        "Dashboard" => "Deputy watches the whole town from here, partner.",
        "My parts" => "Deputy rounds up every part in the stable.",
        "All sensors" => "Every number in the ledger. Deputy reads them all.",
        "Alerts" => "Hot parts get a wanted poster. Deputy keeps them here.",
        "History" => "The trail log. Deputy writes down where the heat went.",
        "Drive health" => "Doc's office. Deputy checks your drives here.",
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

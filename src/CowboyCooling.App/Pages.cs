namespace CowboyCooling.App;

/// <summary>One sidebar tab: plain name, small Western title, and its subtabs.</summary>
public sealed record Page(string Name, string Western, string Tip, IReadOnlyList<SubPage> SubPages);

/// <summary>One subtab and what it shows (also its tooltip).</summary>
public sealed record SubPage(string Name, string Shows);

public static class Pages
{
    public static readonly IReadOnlyList<Page> All = new[]
    {
        new Page("Dashboard", "The Town", "One card per main part, with its temperature and level.", new[]
        {
            new SubPage("Overview", "One card per main part: big temperature, level color and word, load %, and a 60-second line."),
            new SubPage("Last Rodeo", "A short report of the last game session: highest and average temperatures, any throttling, and how long you played."),
            new SubPage("Sheriff Badges", "Ten pixel badges for good habits, for example a week with no Danger alert."),
        }),
        new Page("My Parts", "The Stable", "Your parts list: name, model, speed and size.", new[]
        {
            new SubPage("CPU", "Name, cores and threads, base and boost speed, socket, and the CPU's own temperature limit."),
            new SubPage("Graphics Card", "Name, video memory, driver version, and clock speeds."),
            new SubPage("RAM", "Total size, speed, number of sticks, and the slots they use."),
            new SubPage("Motherboard", "Maker, model, chipset and BIOS version (read only)."),
            new SubPage("Drives", "Each drive: name, type (NVMe, SATA SSD, hard disk), size and free space."),
            new SubPage("Fans", "Each fan that the board reports, with its current speed."),
        }),
        new Page("All Sensors", "The Ledger", "Every sensor, with now, lowest and highest value.", new[]
        {
            new SubPage("All", "Every sensor in one list, grouped by part."),
            new SubPage("Temps", "Only temperatures, with now, lowest and highest since start."),
            new SubPage("Fans", "Fan speeds in RPM."),
            new SubPage("Clocks", "CPU and Graphics Card clock speeds."),
            new SubPage("Load and Power", "Load % and power use in watts for each part that reports it."),
        }),
        new Page("Alerts", "Wanted Posters", "Hot and Danger events, shown as wanted posters.", new[]
        {
            new SubPage("Active Now", "Parts that are Hot or in Danger right now."),
            new SubPage("Past Alerts", "Every Hot or Danger event of this session as a wanted poster: part, temperature, and time."),
            new SubPage("Fix My Cooling", "A checkup of the values now: common cooling problems (stopped fan, hot CPU while not busy, poor airflow, warm drive) and the steps that fix them. The Dust Check sees a slow rise over weeks."),
        }),
        new Page("History", "Trail Log", "Graphs of where the heat went.", new[]
        {
            new SubPage("Last Hour", "Temperature graph for the last hour."),
            new SubPage("Today", "Temperature graph for today."),
            new SubPage("This Week", "Highest temperature for each day of the week."),
            new SubPage("Rodeo Sessions", "A list of past game sessions with their rodeo reports."),
            new SubPage("Snapshots", "Take a one-minute snapshot before and after you clean the PC or change fans or paste, then compare them."),
            new SubPage("Daily Roundups", "One short note per day for the last 30 days: highest temperatures, alerts and game time."),
        }),
        new Page("Drive Health", "Doc's Office", "Health and wear of your drives.", new[]
        {
            new SubPage("Health", "\"Drive is healthy\", \"Check this drive\" or \"Drive reports problems\", in plain words, for NVMe, SATA SSDs and hard disks."),
            new SubPage("Wear and Life", "How much of the drive's write life is used, and power-on hours."),
            new SubPage("Details", "The drive's own SMART values, for experts."),
        }),
        new Page("Settings", "General Store", "Warning Lines, display, mascot, Rodeo Mode, reports and About.", new[]
        {
            new SubPage("Warning Lines", "The Warm, Hot and Danger line for each part. You can change each line."),
            new SubPage("Display", "Dark or light colors, °C or °F, and update speed (1, 2 or 5 seconds)."),
            new SubPage("Mascot and Sounds", "Show or hide Deputy and Chilly Filly, holiday costumes, the Daily Roundup, and optional 8-bit sounds (off by default)."),
            new SubPage("Rodeo Mode", "Turn Rodeo Mode on or off. It finds games by program names on this PC only and sends nothing."),
            new SubPage("Report and Request", "Report a Bug or request a feature. You see the full text before anything is sent."),
            new SubPage("About", "Version, licenses (Rye and Zilla Slab fonts: SIL Open Font License 1.1), and the privacy promise: Cowboy Cooling sends nothing."),
        }),
    };
}

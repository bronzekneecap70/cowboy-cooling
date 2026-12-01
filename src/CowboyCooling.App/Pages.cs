namespace CowboyCooling.App;

/// <summary>One sidebar tab: plain name, small Western title, and its subtabs.</summary>
public sealed record Page(string Name, string Western, string Tip, IReadOnlyList<SubPage> SubPages);

/// <summary>One subtab and what it will show (Part 1 shows this text as a placeholder).</summary>
public sealed record SubPage(string Name, string Shows);

public static class Pages
{
    public static readonly IReadOnlyList<Page> All = new[]
    {
        new Page("Dashboard", "The Town", "One card per main part, with its temperature and level.", new[]
        {
            new SubPage("Overview", "One card per main part: big temperature, level color and word, load %, and a 60-second line."),
            new SubPage("Last rodeo", "A short report of the last game session: highest and average temperatures, any throttling, and how long you played."),
        }),
        new Page("My parts", "The Stable", "Your parts list: name, model, speed and size.", new[]
        {
            new SubPage("CPU", "Name, cores and threads, base and boost speed, socket, and the CPU's own temperature limit."),
            new SubPage("Graphics card", "Name, video memory, driver version, and clock speeds."),
            new SubPage("RAM", "Total size, speed, number of sticks, and the slots they use."),
            new SubPage("Motherboard", "Maker, model, chipset and BIOS version (read only)."),
            new SubPage("Drives", "Each drive: name, type (NVMe, SATA SSD, hard disk), size and free space."),
            new SubPage("Fans", "Each fan that the board reports, with its current speed."),
        }),
        new Page("All sensors", "The Ledger", "Every sensor, with now, lowest and highest value.", new[]
        {
            new SubPage("All", "Every sensor in one list, grouped by part."),
            new SubPage("Temps", "Only temperatures, with now, lowest and highest since start."),
            new SubPage("Fans", "Fan speeds in RPM."),
            new SubPage("Clocks", "CPU and graphics card clock speeds."),
            new SubPage("Load and power", "Load % and power use in watts for each part that reports it."),
        }),
        new Page("Alerts", "Wanted Posters", "Hot and Danger events, shown as wanted posters.", new[]
        {
            new SubPage("Active now", "Parts that are Hot or in Danger right now."),
            new SubPage("Past alerts", "Every Hot or Danger event of this session as a wanted poster: part, temperature, and time."),
            new SubPage("Fix my cooling", "A checkup of the values now: common cooling problems (stopped fan, hot CPU while not busy, poor airflow, warm drive) and the steps that fix them."),
        }),
        new Page("History", "Trail Log", "Graphs of where the heat went.", new[]
        {
            new SubPage("Last hour", "Temperature graph for the last hour."),
            new SubPage("Today", "Temperature graph for today."),
            new SubPage("This week", "Highest temperature for each day of the week."),
            new SubPage("Rodeo sessions", "A list of past game sessions with their rodeo reports."),
        }),
        new Page("Drive health", "Doc's Office", "Health and wear of your drives.", new[]
        {
            new SubPage("Health", "\"Drive is healthy\" or \"Drive reports problems\", in plain words."),
            new SubPage("Wear and life", "How much of the drive's write life is used, and power-on hours."),
            new SubPage("Details", "The drive's own SMART values, for experts."),
        }),
        new Page("Settings", "General Store", "Warning lines, display, mascot, Rodeo mode, reports and About.", new[]
        {
            new SubPage("Warning lines", "The Warm, Hot and Danger line for each part. You can change each line."),
            new SubPage("Display", "Dark or light colors, °C or °F, and update speed (1, 2 or 5 seconds)."),
            new SubPage("Mascot and sounds", "Show or hide Deputy and Chilly Filly, holiday costumes, and optional 8-bit sounds (off by default)."),
            new SubPage("Rodeo mode", "Turn Rodeo mode on or off. It finds games by program names on this PC only and sends nothing."),
            new SubPage("Report and request", "Report a bug or request a feature. You see the full text before anything is sent."),
            new SubPage("About", "Version, licenses (Rye and Zilla Slab fonts: SIL Open Font License 1.1), and the privacy promise: Cowboy Cooling sends nothing."),
        }),
    };
}

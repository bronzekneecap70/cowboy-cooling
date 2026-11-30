namespace CowboyCooling.Core.Alerts;

/// <summary>The four warning levels. Each level always has a color, a word and an icon (never color alone).</summary>
public enum AlertLevel
{
    Ok = 0,
    Warm = 1,
    Hot = 2,
    Danger = 3,
}

public static class AlertLevelText
{
    /// <summary>Short word shown on a card.</summary>
    public static string Word(AlertLevel level) => level switch
    {
        AlertLevel.Ok => "OK",
        AlertLevel.Warm => "Warm",
        AlertLevel.Hot => "Hot",
        _ => "Danger",
    };

    /// <summary>Hover explanation for the level tag.</summary>
    public static string Explain(AlertLevel level) => level switch
    {
        AlertLevel.Ok => "The part is at a normal temperature.",
        AlertLevel.Warm => "The part is warmer than normal. This is often OK while you play a game.",
        AlertLevel.Hot => "The part is hot. Look at the load and the fans. Clean dust if the part is hot often.",
        _ => "The part is near its safe limit. Close heavy programs and look at the fans now.",
    };
}

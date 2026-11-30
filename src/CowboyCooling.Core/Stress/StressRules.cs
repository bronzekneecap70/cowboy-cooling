namespace CowboyCooling.Core.Stress;

public enum StressStop { None, Done, Hot, Danger, FanStopped, NoTemperature, User, Error }

/// <summary>What the stress test sees on one tick.</summary>
public sealed record StressSample(double Seconds, double? GpuTempC, double HotLineC, double DangerLineC, IReadOnlyList<double?> GpuFanRpm);

/// <summary>
/// Stop rules for the short graphics card stress test (owner 2026-11-30: GPU only, 3 minutes, stop rules A).
/// The test stops at once (no 10-second wait) at the Hot line, at Danger, if a graphics card fan stops while the
/// card is warm, if the temperature cannot be read, at the end of the time, or when the user presses a key.
/// </summary>
public static class StressRules
{
    public const double DurationSeconds = 180;

    /// <summary>Graphics card fans may stand still while the card is cool (zero-RPM mode). Above this, a stopped fan is a fault.</summary>
    public const double FanMustTurnAboveC = 65;

    /// <summary>Ticks in a row with no temperature before the test stops.</summary>
    public const int MissingTicksAllowed = 2;

    public static StressStop Check(StressSample s, int missingTicks)
    {
        if (s.GpuTempC is not { } t) return missingTicks >= MissingTicksAllowed ? StressStop.NoTemperature : StressStop.None;
        if (t >= s.DangerLineC) return StressStop.Danger;
        if (t >= s.HotLineC) return StressStop.Hot;
        if (t >= FanMustTurnAboveC && s.GpuFanRpm.Any(r => r is < 1)) return StressStop.FanStopped;
        if (s.Seconds >= DurationSeconds) return StressStop.Done;
        return StressStop.None;
    }

    public static string Explain(StressStop stop) => stop switch
    {
        StressStop.Done => "The test ran the full 3 minutes.",
        StressStop.Hot => "The graphics card reached its Hot line, so I stopped the test at once.",
        StressStop.Danger => "The graphics card reached its Danger line, so I stopped the test at once.",
        StressStop.FanStopped => "A graphics card fan stopped while the card was warm, so I stopped the test at once.",
        StressStop.NoTemperature => "I could not read the graphics card temperature, so I stopped the test. I never run a test blind.",
        StressStop.User => "You stopped the test.",
        StressStop.Error => "The test could not run on this graphics card.",
        _ => "",
    };

    /// <summary>The verdict for the result card.</summary>
    public static string Verdict(StressStop stop, double maxC, double warmLineC) => stop switch
    {
        StressStop.Done when maxC < warmLineC => "Cool as a cactus. Your graphics card cooling handles full load well.",
        StressStop.Done => "Your graphics card got warm, but stayed under its Hot line. The cooling is OK. Fix my cooling has tips to do better.",
        StressStop.Hot or StressStop.Danger or StressStop.FanStopped => "Your graphics card cooling needs work. Open Alerts > Fix my cooling for the steps.",
        _ => "No verdict: the test did not run long enough.",
    };
}

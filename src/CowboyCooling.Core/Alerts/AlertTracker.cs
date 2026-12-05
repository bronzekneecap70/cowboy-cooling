namespace CowboyCooling.Core.Alerts;

/// <summary>
/// Follows one sensor over time. A part goes UP a level only after it stays at or above that line
/// for <see cref="RiseDelay"/> (stops alerts on short spikes). It goes DOWN only when it is
/// <see cref="FallMargin"/> degrees under the line of its current level (stops flicker).
/// </summary>
public sealed class AlertTracker
{
    public static readonly TimeSpan RiseDelay = TimeSpan.FromSeconds(10);
    public const double FallMargin = 3.0;

    private ThresholdSet _lines;
    private AlertLevel _pending = AlertLevel.Ok;
    private DateTime? _pendingSince;

    public AlertTracker(ThresholdSet lines)
    {
        if (!lines.IsValid) throw new ArgumentException("Warning lines must go up: warm < hot < danger.", nameof(lines));
        _lines = lines;
    }

    public AlertLevel Level { get; private set; } = AlertLevel.Ok;

    /// <summary>The time of the last reading.</summary>
    public DateTime? LastReading { get; private set; }

    /// <summary>
    /// The level when no reading came in. A short gap keeps the last level (a part in Danger does not drop to OK
    /// for one missing reading); after <see cref="RiseDelay"/> without readings the part counts as OK again.
    /// </summary>
    public AlertLevel LevelWithoutReading(DateTime at) =>
        LastReading is { } last && at - last <= RiseDelay ? Level : AlertLevel.Ok;

    /// <summary>Changes the lines (the user edited them in Settings). The current level stays until the next reading.</summary>
    public void SetLines(ThresholdSet lines)
    {
        if (!lines.IsValid) throw new ArgumentException("Warning lines must go up: warm < hot < danger.", nameof(lines));
        _lines = lines;
    }

    /// <summary>Adds one reading and returns the level after it.</summary>
    public AlertLevel Add(double celsius, DateTime at)
    {
        LastReading = at;
        var raw = _lines.LevelFor(celsius);

        if (raw > Level)
        {
            // While waiting, remember the LOWEST level seen: the part must hold a level for the whole wait.
            if (_pendingSince is null) { _pendingSince = at; _pending = raw; }
            else if (raw < _pending) _pending = raw;

            if (at - _pendingSince.Value >= RiseDelay)
            {
                Level = _pending;
                _pendingSince = null;
            }
            return Level;
        }

        _pendingSince = null;

        // Go down step by step: each step needs the reading to be FallMargin under that level's line.
        while (Level > AlertLevel.Ok && celsius <= _lines.LineFor(Level) - FallMargin)
            Level--;
        return Level;
    }
}

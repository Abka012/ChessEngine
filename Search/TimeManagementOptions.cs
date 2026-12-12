/// <summary>
/// Tunable time-allocation parameters. The defaults are starting points, not
/// hard assumptions: callers (UCI options, match configuration, tests) can
/// override every value.
/// </summary>
public sealed class TimeManagementOptions
{
    /// <summary>Estimated moves until the next time control when none is given.</summary>
    public int HorizonMoves { get; set; } = 50;

    /// <summary>Maximum fraction of the remaining clock to target for one move.</summary>
    public double MaxTimeFraction { get; set; } = 0.05;

    /// <summary>Hard limit as a multiple of the soft target.</summary>
    public double HardMultiplier { get; set; } = 1.6;

    /// <summary>Fraction of the increment added to the base allocation.</summary>
    public double IncrementFraction { get; set; } = 0.75;

    /// <summary>Minimum soft target, still clamped to the safe remaining time.</summary>
    public int MinThinkMs { get; set; } = 10;

    public TimeManagementOptions Clone() => new()
    {
        HorizonMoves = HorizonMoves,
        MaxTimeFraction = MaxTimeFraction,
        HardMultiplier = HardMultiplier,
        IncrementFraction = IncrementFraction,
        MinThinkMs = MinThinkMs,
    };
}

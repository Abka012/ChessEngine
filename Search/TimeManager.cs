/// <summary>
/// Allocates thinking time for clock-based and fixed time controls.
/// </summary>
public static class TimeManager
{
    private const int DefaultOverheadMs = 10;   // starting safety margin; configurable

    /// <summary>
    /// Build <see cref="SearchLimits"/> from a <c>go</c> command.
    /// </summary>
    /// <param name="depth">Explicit depth from <c>go depth N</c>, or null.</param>
    /// <param name="movetimeMs">Fixed time per move from <c>go movetime N</c>, or null.</param>
    /// <param name="myTimeMs">My remaining clock (wtime/btime), or null.</param>
    /// <param name="opponentTimeMs">Opponent remaining clock, or null.</param>
    /// <param name="myIncMs">My increment (winc/binc), or null.</param>
    /// <param name="opponentIncMs">Opponent increment, or null.</param>
    /// <param name="movestogo">Moves remaining until the next time control, or null.</param>
    /// <param name="overheadMs">Move overhead safety margin in milliseconds.</param>
    /// <param name="options">Time-allocation parameters. Null uses the defaults.</param>
    /// <param name="token">Cancellation token.</param>
    public static SearchLimits FromGo(
        int? depth = null,
        int? movetimeMs = null,
        int? myTimeMs = null,
        int? opponentTimeMs = null,
        int? myIncMs = null,
        int? opponentIncMs = null,
        int? movestogo = null,
        int overheadMs = DefaultOverheadMs,
        CancellationToken token = default,
        TimeManagementOptions? options = null)
    {
        _ = opponentTimeMs;
        _ = opponentIncMs;

        var limits = new SearchLimits
        {
            MaxDepth = depth ?? SearchLimits.MaxDepthDefault,
            Token = token,
        };

        overheadMs = Math.Max(0, overheadMs);

        if (movetimeMs.HasValue && movetimeMs.Value > 0)
        {
            // A fixed movetime is a hard deadline: do not deliberately spend
            // twice the requested time finishing an iteration.
            int m = movetimeMs.Value;
            limits.SoftLimit = TimeSpan.FromMilliseconds(m);
            limits.HardLimit = TimeSpan.FromMilliseconds(m);
            return limits;
        }

        if (myTimeMs.HasValue)
        {
            if (myTimeMs.Value <= 0)
            {
                // A zero/expired clock must not fall through to an unlimited
                // search. Return the shortest possible deadline instead.
                limits.SoftLimit = TimeSpan.FromMilliseconds(1);
                limits.HardLimit = TimeSpan.FromMilliseconds(1);
                return limits;
            }

            TimeManagementOptions o = options ?? new TimeManagementOptions();

            int myTime = myTimeMs.Value;
            int inc = Math.Max(0, myIncMs ?? 0);
            int horizon = movestogo is > 0 ? movestogo.Value : o.HorizonMoves;
            horizon = Math.Max(1, horizon);

            double maxFraction = Math.Clamp(o.MaxTimeFraction, 0.0001, 1.0);
            double hardMultiplier = Math.Max(1.0, o.HardMultiplier);
            double incrementFraction = Math.Clamp(o.IncrementFraction, 0.0, 1.0);
            int minThinkMs = Math.Max(0, o.MinThinkMs);

            // Base allocation: spread the remaining clock over the expected
            // number of moves, plus a fraction of the increment.
            double baseMs = (double)myTime / horizon;
            double allocMs = baseMs + incrementFraction * inc;

            // Never plan to spend more than the clock we actually have left,
            // minus the move overhead. The overhead accounts for the UCI round
            // trip and process scheduling, not search time.
            double safeMs = Math.Max(1, myTime - overheadMs);

            // Soft target: never more than the configured fraction of the
            // remaining clock, and never below the configured minimum.
            double softMs = Math.Min(allocMs, maxFraction * myTime);
            softMs = Math.Max(softMs, minThinkMs);
            softMs = Math.Min(softMs, safeMs);

            // Hard limit: stop well before we run out of time.
            double hardMs = Math.Min(hardMultiplier * softMs, safeMs);
            hardMs = Math.Max(hardMs, softMs);

            limits.SoftLimit = TimeSpan.FromMilliseconds(softMs);
            limits.HardLimit = TimeSpan.FromMilliseconds(Math.Max(hardMs, softMs));
        }

        return limits;
    }
}

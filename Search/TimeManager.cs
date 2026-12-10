/// <summary>
/// Allocates thinking time for clock-based and fixed time controls.
/// </summary>
public static class TimeManager
{
    private const double TimeFraction = 0.20;   // max fraction of remaining clock to spend
    private const double HardMultiplier = 1.6;  // hard limit = 1.6 x soft target
    private const int DefaultOverheadMs = 50;   // safety margin so we never flag on time
    private const int DefaultMovestogo = 30;

    /// <summary>
    /// Build <see cref="SearchLimits"/> from a <c>go</c> command.
    /// </summary>
    /// <param name="depth">Explicit depth from <c>go depth N</c>, or null.</param>
    /// <param name="movetimeMs">Fixed time per move from <c>go movetime N</c>, or null.</param>
    /// <param name="myTimeMs">My remaining clock (wtime/btime), or null.</param>
    /// <param name="opponentTimeMs">Opponent remaining clock, or null.</param>
    /// <param name="myIncMs">My increment (winc/binc), or null.</param>
    /// <param name="opponentIncMs">Opponent increment, or null.</param>
    /// <param name="movestogo">Estimated moves remaining until next time control, or null.</param>
    /// <param name="overheadMs">Move overhead safety margin in milliseconds.</param>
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
        CancellationToken token = default)
    {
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

        if (myTimeMs.HasValue && myTimeMs.Value > 0)
        {
            int myTime = myTimeMs.Value;
            int inc = myIncMs ?? 0;
            int movestogoValue = movestogo ?? DefaultMovestogo;

            // Base allocation: spread remaining clock over the rest of the game,
            // plus a fraction of the increment.
            double baseMs = (double)myTime / Math.Max(movestogoValue, 1);
            double allocMs = baseMs + 0.75 * inc;

            // Never plan to spend more than the clock we actually have left.
            double safeMs = Math.Max(1, myTime - overheadMs);

            // Soft target: never more than TimeFraction of the remaining clock.
            double softMs = Math.Min(allocMs, TimeFraction * myTime);
            softMs = Math.Max(softMs, 100); // at least think a little
            softMs = Math.Min(softMs, safeMs);

            // Hard limit: stop well before we run out of time.
            double hardMs = Math.Min(HardMultiplier * softMs, safeMs);
            hardMs = Math.Max(hardMs, Math.Min(softMs * 1.1, safeMs));

            limits.SoftLimit = TimeSpan.FromMilliseconds(softMs);
            limits.HardLimit = TimeSpan.FromMilliseconds(Math.Max(hardMs, softMs));
        }

        return limits;
    }
}

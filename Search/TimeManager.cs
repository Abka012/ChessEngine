/// <summary>
/// Allocates thinking time for clock-based and fixed time controls.
/// </summary>
public static class TimeManager
{
    private const double TimeFraction = 0.20;   // max fraction of remaining clock to spend
    private const double HardMultiplier = 1.6;  // hard limit = 1.6 x soft target
    private const int OverheadMs = 50;          // safety margin so we never flag on time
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
    /// <param name="token">Cancellation token.</param>
    public static SearchLimits FromGo(
        int? depth = null,
        int? movetimeMs = null,
        int? myTimeMs = null,
        int? opponentTimeMs = null,
        int? myIncMs = null,
        int? opponentIncMs = null,
        int? movestogo = null,
        CancellationToken token = default)
    {
        var limits = new SearchLimits
        {
            MaxDepth = depth ?? 64,
            Token = token,
        };

        if (movetimeMs.HasValue && movetimeMs.Value > 0)
        {
            int m = movetimeMs.Value;
            limits.SoftLimit = TimeSpan.FromMilliseconds(m);
            limits.HardLimit = TimeSpan.FromMilliseconds(Math.Max(m, m * 2));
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

            // Soft target: never more than TimeFraction of the remaining clock.
            double softMs = Math.Min(allocMs, TimeFraction * myTime);
            softMs = Math.Max(softMs, 100); // at least think a little

            // Hard limit: stop well before we run out of time.
            double hardMs = Math.Min(HardMultiplier * softMs, myTime - OverheadMs);
            hardMs = Math.Max(hardMs, softMs * 1.1);

            limits.SoftLimit = TimeSpan.FromMilliseconds(softMs);
            limits.HardLimit = TimeSpan.FromMilliseconds(Math.Max(hardMs, softMs + OverheadMs));
        }

        return limits;
    }
}

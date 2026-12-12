/// <summary>
/// Limits and constraints for a search.
/// </summary>
public sealed class SearchLimits
{
    /// <summary>Defensive maximum search depth (default 256 plies).
    /// Used when no explicit depth is requested, e.g. timed searches.
    /// Fixed-depth searches use the requested depth directly; timed searches
    /// iterate until time expires or the search is stopped.</summary>
    public const int MaxDepthDefault = 256;

    /// <summary>Maximum depth to iterate to.</summary>
    public int MaxDepth { get; set; } = MaxDepthDefault;

    /// <summary>Target time to finish by (soft). The search tries to complete the
    /// current iteration before this.</summary>
    public TimeSpan? SoftLimit { get; set; }

    /// <summary>Absolute latest time to stop by (hard).</summary>
    public TimeSpan? HardLimit { get; set; }

    /// <summary>Maximum nodes to search.</summary>
    public long MaxNodes { get; set; } = long.MaxValue;

    /// <summary>
    /// Clear the transposition table before searching. Set for fixed-depth
    /// analysis searches so their result does not depend on positions searched
    /// earlier in the same process; clock games keep the table across moves.
    /// </summary>
    public bool ClearTable { get; set; }

    /// <summary>Cancellation token to stop the search.</summary>
    public CancellationToken Token { get; set; }

    /// <summary>Number of search threads (root parallelism).</summary>
    public int Threads { get; set; } = 1;

    /// <summary>
    /// Position keys from the game history, including the current root position.
    /// Used for repetition detection. Null means no external history.
    /// </summary>
    public IReadOnlyList<ulong>? GameHistory { get; set; }

    public static SearchLimits Depth(int depth) => new()
    {
        MaxDepth = depth,
        // Fixed-depth analysis must not inherit entries from earlier searches;
        // those can change both the chosen move and the reported seldepth.
        ClearTable = true,
    };
    public static SearchLimits Movetime(int milliseconds) =>
        new() { SoftLimit = TimeSpan.FromMilliseconds(milliseconds),
                HardLimit = TimeSpan.FromMilliseconds(milliseconds) };
}

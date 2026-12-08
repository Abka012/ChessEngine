/// <summary>
/// Limits and constraints for a search.
/// </summary>
public sealed class SearchLimits
{
    /// <summary>Maximum depth to iterate to (default 64).</summary>
    public int MaxDepth { get; set; } = 64;

    /// <summary>Target time to finish by (soft). The search tries to complete the
    /// current iteration before this.</summary>
    public TimeSpan? SoftLimit { get; set; }

    /// <summary>Absolute latest time to stop by (hard).</summary>
    public TimeSpan? HardLimit { get; set; }

    /// <summary>Maximum nodes to search.</summary>
    public long MaxNodes { get; set; } = long.MaxValue;

    /// <summary>Cancellation token to stop the search.</summary>
    public CancellationToken Token { get; set; }

    /// <summary>Number of search threads (root parallelism).</summary>
    public int Threads { get; set; } = 1;

    public static SearchLimits Depth(int depth) => new() { MaxDepth = depth };
    public static SearchLimits Movetime(int milliseconds) =>
        new() { SoftLimit = TimeSpan.FromMilliseconds(milliseconds),
                HardLimit = TimeSpan.FromMilliseconds(milliseconds * 2) };
}

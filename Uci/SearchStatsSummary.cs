/// <summary>
/// Aggregated search statistics for one engine in a game or match. Book moves
/// are counted separately and excluded from depth, node, time, NPS, and TT-hit
/// averages.
/// </summary>
public sealed class SearchStatsSummary
{
    /// <summary>Non-book moves, including roots that were not searched to depth 1.</summary>
    public int SearchedMoves { get; init; }
    public int BookMoves { get; init; }

    /// <summary>
    /// Non-book moves with a completed depth of at least 1. Terminal/draw
    /// roots and searches interrupted before depth 1 are excluded.
    /// </summary>
    public int CompletedDepthMoves { get; init; }

    /// <summary>Non-book moves with no completed depth (not depth samples).</summary>
    public int MovesWithoutCompletedDepth { get; init; }

    /// <summary>Non-book moves that had a requested depth (fixed-depth matches).</summary>
    public int RequestedDepthMoves { get; init; }

    /// <summary>Moves whose completed depth reached the requested depth.</summary>
    public int MovesReachingRequestedDepth { get; init; }

    public double AverageCompletedDepth { get; init; }
    public long TotalNodes { get; init; }
    public double AverageNodesPerMove { get; init; }
    public double TotalSearchTimeMs { get; init; }
    public double AverageSearchTimeMs { get; init; }
    public double Nps { get; init; }
    public long TotalTTHits { get; init; }
    public double AverageTTHitsPerMove { get; init; }

    /// <summary>Average seldepth over moves that reported one.</summary>
    public double AverageSelDepth { get; init; }

    /// <summary>Maximum seldepth reported by any move in this summary.</summary>
    public int MaxSelDepth { get; init; }

    /// <summary>Number of moves that reported a seldepth.</summary>
    public int SelDepthMoves { get; init; }

    /// <summary>Whether at least one move reported seldepth.</summary>
    public bool SelDepthAvailable { get; init; }

    /// <summary>Whether at least one move reported TT hits.</summary>
    public bool TTHitsAvailable { get; init; }

    /// <summary>
    /// Whether the engine reported book usage (via its statistics block).
    /// When false, <see cref="BookMoves"/> cannot be distinguished from
    /// "not reported" and must not be presented as a confirmed count.
    /// </summary>
    public bool BookUsageKnown { get; init; }

    /// <summary>Search status counts over non-book moves.</summary>
    public IReadOnlyDictionary<string, int> StatusCounts { get; init; } =
        new Dictionary<string, int>();
}

/// <summary>
/// Builds <see cref="SearchStatsSummary"/> values from per-move records. All
/// statistics use total nodes divided by total search time for NPS, never an
/// average of per-move NPS values.
/// </summary>
internal static class SearchStatsAccumulator
{
    public static SearchStatsSummary Summarize(IEnumerable<MatchMoveStats> moves)
    {
        int searchedMoves = 0;
        int bookMoves = 0;
        int completedDepthMoves = 0;
        int noCompletedDepth = 0;
        int requestedDepthMoves = 0;
        int reachedRequestedDepth = 0;
        double depthSum = 0;
        double timeSum = 0;
        long nodes = 0;
        long ttHits = 0;
        bool ttHitsAvailable = false;
        bool bookUsageKnown = false;
        double selDepthSum = 0;
        int maxSelDepth = 0;
        int selDepthMoves = 0;
        var statusCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (MatchMoveStats move in moves)
        {
            bookUsageKnown |= move.StatisticsBlockAvailable;

            if (move.IsBookMove)
            {
                bookMoves++;
                continue;
            }

            searchedMoves++;
            if (move.CompletedDepth > 0)
            {
                completedDepthMoves++;
                depthSum += move.CompletedDepth;
            }
            else
            {
                noCompletedDepth++;
            }

            if (move.RequestedDepth > 0)
            {
                requestedDepthMoves++;
                if (move.CompletedDepth >= move.RequestedDepth)
                    reachedRequestedDepth++;
            }

            if (move.SelDepth > 0)
            {
                selDepthMoves++;
                selDepthSum += move.SelDepth;
                if (move.SelDepth > maxSelDepth)
                    maxSelDepth = move.SelDepth;
            }

            nodes += move.Nodes;
            timeSum += move.SearchTimeMs > 0 ? move.SearchTimeMs : move.ElapsedMs;
            ttHits += move.TThits;
            ttHitsAvailable |= move.TTHitsAvailable;

            string status = string.IsNullOrWhiteSpace(move.Status) ? "Unknown" : move.Status;
            statusCounts[status] = statusCounts.TryGetValue(status, out int count)
                ? count + 1
                : 1;
        }

        return new SearchStatsSummary
        {
            SearchedMoves = searchedMoves,
            BookMoves = bookMoves,
            CompletedDepthMoves = completedDepthMoves,
            MovesWithoutCompletedDepth = noCompletedDepth,
            RequestedDepthMoves = requestedDepthMoves,
            MovesReachingRequestedDepth = reachedRequestedDepth,
            AverageCompletedDepth = completedDepthMoves > 0 ? depthSum / completedDepthMoves : 0,
            TotalNodes = nodes,
            AverageNodesPerMove = searchedMoves > 0 ? (double)nodes / searchedMoves : 0,
            TotalSearchTimeMs = timeSum,
            AverageSearchTimeMs = searchedMoves > 0 ? timeSum / searchedMoves : 0,
            Nps = timeSum > 0 ? nodes / (timeSum / 1000.0) : 0,
            TotalTTHits = ttHits,
            AverageTTHitsPerMove = searchedMoves > 0 ? (double)ttHits / searchedMoves : 0,
            TTHitsAvailable = ttHitsAvailable,
            BookUsageKnown = bookUsageKnown,
            AverageSelDepth = selDepthMoves > 0 ? selDepthSum / selDepthMoves : 0,
            MaxSelDepth = maxSelDepth,
            SelDepthMoves = selDepthMoves,
            SelDepthAvailable = selDepthMoves > 0,
            StatusCounts = statusCounts,
        };
    }
}

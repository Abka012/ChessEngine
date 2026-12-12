namespace ChessEngine.Tests;

/// <summary>
/// Tests for match-wide aggregation and parsing of the engine statistics block.
/// </summary>
public class MatchStatisticsTests
{
    [Fact]
    public void ComputeAverageStats_UsesEveryNonBookMove()
    {
        var result = new MatchResult();
        result.MoveStats.AddRange(new[]
        {
            Move(isEngineA: true, book: false, depth: 5, nodes: 100, timeMs: 10, ttHits: 3),
            Move(isEngineA: true, book: false, depth: 7, nodes: 300, timeMs: 30, ttHits: 9),
            Move(isEngineA: true, book: true, depth: 0, nodes: 1, timeMs: 0, ttHits: 0),
            Move(isEngineA: false, book: false, depth: 6, nodes: 200, timeMs: 20, ttHits: 4),
            Move(isEngineA: false, book: true, depth: 0, nodes: 1, timeMs: 0, ttHits: 0),
        });

        MatchRunner.ComputeAverageStats(result);

        Assert.Equal(6.0, result.EngineAAvgDepth);
        Assert.Equal(200.0, result.EngineAAvgNodes);
        Assert.Equal(20.0, result.EngineAAvgTimeMs);
        Assert.Equal(10_000.0, result.EngineAAvgNps);
        Assert.Equal(6.0, result.EngineAAvgTTHits);
        Assert.Equal(1, result.EngineABookMoves);

        Assert.Equal(6.0, result.EngineBAvgDepth);
        Assert.Equal(200.0, result.EngineBAvgNodes);
        Assert.Equal(20.0, result.EngineBAvgTimeMs);
        Assert.Equal(10_000.0, result.EngineBAvgNps);
        Assert.Equal(4.0, result.EngineBAvgTTHits);
        Assert.Equal(1, result.EngineBBookMoves);
    }

    [Fact]
    public void ComputeAverageStats_FallsBackToWallClockTime()
    {
        var result = new MatchResult();
        result.MoveStats.Add(new MatchMoveStats
        {
            IsEngineA = true,
            CompletedDepth = 3,
            Nodes = 1_000,
            ElapsedMs = 50,
            SearchTimeMs = 0,
        });

        MatchRunner.ComputeAverageStats(result);

        Assert.Equal(50.0, result.EngineAAvgTimeMs);
        Assert.Equal(20_000.0, result.EngineAAvgNps);
    }

    [Fact]
    public void ComputeAverageStats_OnlyBookMoves_LeavesAveragesAtZero()
    {
        var result = new MatchResult();
        result.MoveStats.Add(Move(isEngineA: true, book: true, depth: 0, nodes: 1, timeMs: 0, ttHits: 0));

        MatchRunner.ComputeAverageStats(result);

        Assert.Equal(0, result.EngineAAvgDepth);
        Assert.Equal(0, result.EngineAAvgNodes);
        Assert.Equal(0, result.EngineAAvgNps);
        Assert.Equal(0, result.EngineAAvgTimeMs);
        Assert.Equal(1, result.EngineABookMoves);
    }

    [Fact]
    public void ComputeAverageStats_PopulatesSummariesAndTotals()
    {
        var result = new MatchResult();
        result.MoveStats.AddRange(new[]
        {
            Move(isEngineA: true, book: false, depth: 5, nodes: 100, timeMs: 10,
                ttHits: 3, status: "Completed", ttAvailable: true),
            Move(isEngineA: true, book: false, depth: 7, nodes: 300, timeMs: 30,
                ttHits: 9, status: "Interrupted", ttAvailable: true),
            Move(isEngineA: true, book: true, depth: 0, nodes: 1, timeMs: 0, ttHits: 0),
            Move(isEngineA: false, book: false, depth: 6, nodes: 200, timeMs: 20,
                ttHits: 4, status: "Completed", ttAvailable: false),
        });

        MatchRunner.ComputeAverageStats(result);

        Assert.Equal(2, result.EngineAStats.SearchedMoves);
        Assert.Equal(1, result.EngineAStats.BookMoves);
        Assert.Equal(400, result.EngineAStats.TotalNodes);
        Assert.Equal(40, result.EngineAStats.TotalSearchTimeMs);
        Assert.Equal(10_000, result.EngineAStats.Nps);
        Assert.Equal(12, result.EngineAStats.TotalTTHits);
        Assert.True(result.EngineAStats.TTHitsAvailable);
        Assert.Equal(1, result.EngineAStats.StatusCounts["Interrupted"]);

        Assert.Equal(1, result.EngineBStats.SearchedMoves);
        Assert.Equal(0, result.EngineBStats.BookMoves);
        Assert.False(result.EngineBStats.TTHitsAvailable);
        Assert.Equal(4, result.EngineBStats.TotalTTHits);
    }

    [Fact]
    public void Summarize_MissingTTHitsIsUnavailable()
    {
        SearchStatsSummary summary = SearchStatsAccumulator.Summarize(new[]
        {
            Move(isEngineA: false, book: false, depth: 5, nodes: 100, timeMs: 10,
                ttHits: 0, status: "Completed", ttAvailable: false),
        });

        Assert.False(summary.TTHitsAvailable);
        Assert.Equal(0, summary.TotalTTHits);
    }

    [Fact]
    public void Summarize_NoMoves_ReturnsZeroes()
    {
        SearchStatsSummary summary = SearchStatsAccumulator.Summarize(Array.Empty<MatchMoveStats>());

        Assert.Equal(0, summary.SearchedMoves);
        Assert.Equal(0, summary.BookMoves);
        Assert.Equal(0, summary.TotalNodes);
        Assert.Equal(0, summary.TotalSearchTimeMs);
        Assert.Equal(0, summary.Nps);
        Assert.False(summary.TTHitsAvailable);
        Assert.Empty(summary.StatusCounts);
    }

    [Fact]
    public void ParseSearchStatisticsLine_ParsesAllReportedFields()
    {
        var stats = new UciEngine.SearchStats();

        UciEngine.ParseSearchStatisticsLine("Requested Depth: 20", stats);
        UciEngine.ParseSearchStatisticsLine("Completed Depth: 14", stats);
        UciEngine.ParseSearchStatisticsLine("Nodes: 123456", stats);
        UciEngine.ParseSearchStatisticsLine("NPS: 7654321", stats);
        UciEngine.ParseSearchStatisticsLine("Time: 16.13 ms", stats);
        UciEngine.ParseSearchStatisticsLine("TT Hits: 4242", stats);
        UciEngine.ParseSearchStatisticsLine("Book Move: Yes", stats);
        UciEngine.ParseSearchStatisticsLine("Search Status: Interrupted", stats);

        Assert.Equal(20, stats.RequestedDepth);
        Assert.Equal(14, stats.CompletedDepth);
        Assert.Equal(123456, stats.Nodes);
        Assert.Equal(7654321, stats.Nps);
        Assert.Equal(16.13, stats.TimeMs, 0.001);
        Assert.Equal(4242, stats.TThits);
        Assert.True(stats.IsBookMove);
        Assert.Equal("Interrupted", stats.Status);
    }

    [Fact]
    public void ParseSearchStatisticsLine_IgnoresUnknownAndMalformedLines()
    {
        var stats = new UciEngine.SearchStats();

        UciEngine.ParseSearchStatisticsLine("-----------------", stats);
        UciEngine.ParseSearchStatisticsLine("Not a field", stats);
        UciEngine.ParseSearchStatisticsLine("TT Hits: not-a-number", stats);

        Assert.Equal(0, stats.TThits);
        Assert.Equal(-1, stats.CompletedDepth);
    }

    [Fact]
    public void ComputeAverageStats_ExcludesMovesWithoutCompletedDepth()
    {
        var result = new MatchResult();
        result.MoveStats.AddRange(new[]
        {
            Move(isEngineA: true, book: false, depth: 5, nodes: 100, timeMs: 10, ttHits: 3),
            Move(isEngineA: true, book: false, depth: 5, nodes: 100, timeMs: 10, ttHits: 3),
            // Terminal/draw root: no search depth to average.
            Move(isEngineA: true, book: false, depth: 0, nodes: 0, timeMs: 0, ttHits: 0,
                status: "Draw"),
        });

        MatchRunner.ComputeAverageStats(result);

        Assert.Equal(3, result.EngineAStats.SearchedMoves);
        Assert.Equal(2, result.EngineAStats.CompletedDepthMoves);
        Assert.Equal(1, result.EngineAStats.MovesWithoutCompletedDepth);
        Assert.Equal(5.0, result.EngineAAvgDepth);
    }

    [Fact]
    public void Summarize_TracksSelDepthAverageAndMaximum()
    {
        SearchStatsSummary summary = SearchStatsAccumulator.Summarize(new[]
        {
            MoveWithSelDepth(depth: 5, selDepth: 8),
            MoveWithSelDepth(depth: 6, selDepth: 12),
            // Engines that do not report seldepth must not count as zero samples.
            Move(isEngineA: true, book: false, depth: 4, nodes: 10, timeMs: 1, ttHits: 0),
        });

        Assert.True(summary.SelDepthAvailable);
        Assert.Equal(2, summary.SelDepthMoves);
        Assert.Equal(10.0, summary.AverageSelDepth);
        Assert.Equal(12, summary.MaxSelDepth);
    }

    [Fact]
    public void Summarize_SelDepthUnavailable_WhenNoMoveReportsIt()
    {
        SearchStatsSummary summary = SearchStatsAccumulator.Summarize(new[]
        {
            Move(isEngineA: true, book: false, depth: 5, nodes: 100, timeMs: 10, ttHits: 0),
        });

        Assert.False(summary.SelDepthAvailable);
        Assert.Equal(0, summary.SelDepthMoves);
        Assert.Equal(0, summary.AverageSelDepth);
    }

    [Fact]
    public void ParseSearchStatisticsLine_ParsesSelDepth()
    {
        var stats = new UciEngine.SearchStats();
        UciEngine.ParseSearchStatisticsLine("Sel Depth: 11", stats);
        Assert.Equal(11, stats.SelDepth);
    }

    [Fact]
    public void Summarize_TracksRequestedDepthReached()
    {
        SearchStatsSummary summary = SearchStatsAccumulator.Summarize(new[]
        {
            MoveWithRequestedDepth(completed: 5, requested: 5),
            MoveWithRequestedDepth(completed: 3, requested: 5),
            MoveWithRequestedDepth(completed: 2, requested: 2),
        });

        Assert.Equal(3, summary.RequestedDepthMoves);
        Assert.Equal(2, summary.MovesReachingRequestedDepth);
    }

    private static MatchMoveStats MoveWithRequestedDepth(int completed, int requested) => new()
    {
        IsEngineA = true,
        CompletedDepth = completed,
        RequestedDepth = requested,
        Nodes = 100,
        SearchTimeMs = 10,
        ElapsedMs = 10,
        Status = "Completed",
    };

    private static MatchMoveStats MoveWithSelDepth(int depth, int selDepth) => new()
    {
        IsEngineA = true,
        CompletedDepth = depth,
        SelDepth = selDepth,
        Nodes = 100,
        SearchTimeMs = 10,
        ElapsedMs = 10,
        Status = "Completed",
    };

    private static MatchMoveStats Move(bool isEngineA, bool book,
        int depth, long nodes, double timeMs, long ttHits,
        string status = "Completed", bool ttAvailable = false) => new()
    {
        IsEngineA = isEngineA,
        IsBookMove = book,
        CompletedDepth = depth,
        Nodes = nodes,
        SearchTimeMs = timeMs,
        ElapsedMs = timeMs,
        TThits = ttHits,
        TTHitsAvailable = ttAvailable,
        StatisticsBlockAvailable = ttAvailable,
        Status = status,
    };
}

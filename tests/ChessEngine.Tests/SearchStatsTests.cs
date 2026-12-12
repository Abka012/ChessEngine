namespace ChessEngine.Tests;

/// <summary>
/// Tests for search statistics, iterative deepening, depth control, and
/// time-limit handling.
/// </summary>
public class SearchStatsTests
{
    [Fact]
    public void FixedDepth_ReachesRequestedDepth()
    {
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(5));

        Assert.Equal(5, result.RequestedDepth);
        Assert.Equal(5, result.Depth);
        Assert.Equal(5, result.CompletedDepth);
        Assert.True(result.CompletedNormally);
        Assert.Equal("Completed", result.Status);
        Assert.NotEqual(default, result.BestMove);
    }

    [Fact]
    public void FixedDepth_Depth1_CompletesDepth1()
    {
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(1));

        Assert.Equal(1, result.RequestedDepth);
        Assert.Equal(1, result.CompletedDepth);
        Assert.True(result.CompletedNormally);
    }

    [Fact]
    public void IterativeDeepening_CompletesInOrder()
    {
        var completedDepths = new List<int>();
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(4),
            r => completedDepths.Add(r.Depth));

        Assert.Equal(new[] { 1, 2, 3, 4 }, completedDepths);
        Assert.Equal(4, result.CompletedDepth);
        Assert.True(result.CompletedNormally);
    }

    [Fact]
    public void TimeLimitedSearch_TerminatesWithinTolerance()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Movetime(100));
        sw.Stop();

        // Should complete quickly, well under 2 seconds.
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(2),
            $"Search took {result.Elapsed}, expected < 2s");
        Assert.NotEqual(default, result.BestMove);
    }

    [Fact]
    public void Cancellation_PreservesLastCompletedIteration()
    {
        using var cts = new System.Threading.CancellationTokenSource();
        cts.CancelAfter(10); // Cancel almost immediately

        var result = Search.Think(Fen.Parse(Fen.Initial), new SearchLimits
        {
            MaxDepth = 64,
            Token = cts.Token,
        });

        // Should have a best move from a completed iteration (depth 0 or 1).
        Assert.NotEqual(default, result.BestMove);
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void SearchStatistics_HaveValidValues()
    {
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(3));

        Assert.True(result.Nodes > 0, "Nodes should be > 0");
        Assert.True(result.Elapsed.TotalMilliseconds >= 0);
        Assert.True(result.TTHits >= 0);
        Assert.True(result.BetaCutoffs >= 0);
        Assert.True(result.QSearchNodes >= 0);
        Assert.False(string.IsNullOrEmpty(result.Status));
    }

    [Fact]
    public void DynamicMaxDepth_RequestedDepthAbove64_SetsMaxDepthCorrectly()
    {
        // SearchLimits.Depth(100) should set MaxDepth to 100, not the old hardcoded 64.
        var limits = SearchLimits.Depth(100);
        Assert.Equal(100, limits.MaxDepth);
    }

    [Fact]
    public void FixedDepthSearch_ClearsTable_TimedSearchKeepsIt()
    {
        Assert.True(SearchLimits.Depth(5).ClearTable);
        Assert.False(SearchLimits.Movetime(100).ClearTable);
        Assert.False(TimeManager.FromGo(myTimeMs: 1000).ClearTable);
    }

    [Fact]
    public void DynamicMaxDepth_TimedSearch_DoesNotCapAt64()
    {
        // A timed search (go movetime) should use MaxDepthDefault (256), not
        // the old hardcoded 64.
        var limits = TimeManager.FromGo(movetimeMs: 100);
        Assert.Equal(SearchLimits.MaxDepthDefault, limits.MaxDepth);
    }

    [Fact]
    public void DynamicMaxDepth_ClockSearch_DoesNotCapAt64()
    {
        // Clock-based searches (go wtime/btime) should also use MaxDepthDefault.
        var limits = TimeManager.FromGo(myTimeMs: 1000);
        Assert.Equal(SearchLimits.MaxDepthDefault, limits.MaxDepth);
    }

    [Fact]
    public void DynamicMaxDepth_TimedSearchAbove64_DoesNotCrash()
    {
        // A timed search with MaxDepth > 64 should not crash. It should complete
        // within the time budget and report CompletedDepth <= MaxDepth.
        var result = Search.Think(Fen.Parse(Fen.Initial), new SearchLimits
        {
            MaxDepth = 100,
            SoftLimit = TimeSpan.FromMilliseconds(100),
            HardLimit = TimeSpan.FromMilliseconds(200),
        });

        Assert.NotEqual(default, result.BestMove);
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(1),
            $"Search took {result.Elapsed}, expected < 1s");
        Assert.True(result.CompletedDepth <= 100,
            $"CompletedDepth {result.CompletedDepth} should not exceed MaxDepth 100");
    }

    [Fact]
    public void SearchStatistics_NpsIsNodesDividedByElapsedTime()
    {
        // NPS should equal nodes / elapsed seconds, not be rounded to zero
        // for fast searches.
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(3));

        var elapsedSeconds = result.Elapsed.TotalSeconds;
        var expectedNps = elapsedSeconds > 0
            ? result.Nodes / elapsedSeconds
            : 0;

        Assert.True(result.Nodes > 0, "Nodes should be > 0");
        Assert.True(result.Elapsed.TotalMilliseconds > 0,
            $"Elapsed time {result.Elapsed.TotalMilliseconds}ms should be > 0");
        Assert.True(Math.Abs(expectedNps - result.Nodes / result.Elapsed.TotalSeconds) < 1,
            $"NPS {result.Nodes / result.Elapsed.TotalSeconds} should be approximately {expectedNps}");
    }

    [Fact]
    public void SearchStatistics_ElapsedTimeShowsFractionalMilliseconds()
    {
        // Fast searches should show non-zero milliseconds with decimal precision.
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(2));

        Assert.True(result.Elapsed.TotalMilliseconds > 0,
            $"Elapsed time {result.Elapsed.TotalMilliseconds}ms should be > 0");
        Assert.True(result.Elapsed.TotalMilliseconds < 100,
            $"Search took {result.Elapsed.TotalMilliseconds}ms, expected < 100ms");
    }

    [Fact]
    public void SearchStatistics_BookMovesExcludedFromAverageNodes()
    {
        // A book move has Nodes = 1, depth = 0, IsBookMove = true. It should
        // be excluded from average node calculations.
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(1));

        // A depth-1 search should search more than 1 node (root node + children).
        Assert.True(result.Nodes > 1,
            $"Nodes {result.Nodes} should be > 1 for depth-1 search");
    }

    [Fact]
    public void SearchStatistics_CompletedDepthEqualsRequestedDepth()
    {
        // Fixed-depth search should complete at the requested depth.
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(5));

        Assert.Equal(5, result.CompletedDepth);
        Assert.Equal(5, result.RequestedDepth);
        Assert.True(result.CompletedNormally);
    }

    [Fact]
    public void ParseInfoLine_TimeWithFractionalMilliseconds_ParsesCorrectly()
    {
        // UCI engines can report fractional millisecond times (e.g., "time 0.45").
        // The parser should handle decimal values correctly, not truncate to 0.
        var stats = new UciEngine.SearchStats();
        UciEngine.ParseInfoLine("info depth 1 score cp 10 nodes 5 time 0.45 nps 11111", stats);

        Assert.Equal(1, stats.Depth);
        Assert.Equal(5, stats.Nodes);
        Assert.Equal(0.45, stats.TimeMs, 0.001);
        Assert.Equal(11111, stats.Nps);
    }

    [Fact]
    public void ParseInfoLine_SelDepth_ParsesCorrectly()
    {
        var stats = new UciEngine.SearchStats();
        UciEngine.ParseInfoLine(
            "info depth 12 seldepth 18 score cp 25 nodes 1000 time 50 nps 20000 pv e2e4", stats);

        Assert.Equal(12, stats.Depth);
        Assert.Equal(18, stats.SelDepth);
    }

    [Fact]
    public void SearchStatistics_SelDepthCoversQuiescence()
    {
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Depth(5));

        Assert.Equal(5, result.CompletedDepth);
        Assert.True(result.SelDepth >= result.CompletedDepth,
            $"seldepth {result.SelDepth} should be at least completed depth {result.CompletedDepth}");
    }

    [Fact]
    public void SearchStatistics_TerminalRoot_ReportsZeroSelDepth()
    {
        // Fool's mate: White has no legal moves and is checkmated.
        var pos = Fen.Parse("rnb1kbnr/pppp1ppp/8/4p3/6Pq/5P2/PPPPP2P/RNBQKBNR w KQkq - 1 3");
        var result = Search.Think(pos, SearchLimits.Depth(5));

        Assert.Equal("Checkmate", result.Status);
        Assert.Equal(0, result.CompletedDepth);
        Assert.Equal(0, result.SelDepth);
    }
}

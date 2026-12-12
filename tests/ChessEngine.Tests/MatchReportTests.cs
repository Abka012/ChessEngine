namespace ChessEngine.Tests;

/// <summary>
/// Tests for the shared per-game and match-wide statistics formatting.
/// </summary>
public class MatchReportTests
{
    [Fact]
    public void FormatGameStatistics_ShowsBothSidesAndCountsBookMovesSeparately()
    {
        var outcome = new MatchGameOutcome
        {
            WhiteName = "ChessEngine",
            BlackName = "Stockfish 19",
        };
        outcome.MoveStats.Add(Move(white: true, engineA: true, book: true,
            depth: 0, nodes: 1, timeMs: 0, ttHits: 0, ttAvailable: false,
            status: "Book"));
        outcome.MoveStats.Add(Move(white: true, engineA: true, book: false,
            depth: 6, nodes: 100, timeMs: 10, ttHits: 5, ttAvailable: true,
            status: "Completed"));
        outcome.MoveStats.Add(Move(white: false, engineA: false, book: false,
            depth: 4, nodes: 50, timeMs: 5, ttHits: 0, ttAvailable: false,
            status: "Interrupted"));

        string text = MatchReport.FormatGameStatistics(outcome);

        Assert.Contains("White stats (ChessEngine):", text);
        Assert.Contains("Black stats (Stockfish 19):", text);
        Assert.Contains("Moves searched: 1", text);
        Assert.Contains("Book moves: 1", text);
        Assert.Contains("Average depth: 6.0", text);
        Assert.Contains("Total nodes: 100", text);
        Assert.Contains("Average nodes/move: 100", text);
        Assert.Contains("Total search time: 10.0 ms", text);
        Assert.Contains("Average search time/move: 10.0 ms", text);
        Assert.Contains("NPS: 10,000", text);
        Assert.Contains("TT hits: 5", text);
        Assert.Contains("TT hits: n/a (not reported)", text);
        Assert.Contains("Book moves: unknown (engine does not report book usage)", text);
        Assert.Contains("Statuses: Completed 1", text);
        Assert.Contains("Statuses: Interrupted 1", text);
    }

    [Fact]
    public void FormatGameStatistics_NoSearches_ShowsUnavailableValues()
    {
        var outcome = new MatchGameOutcome
        {
            WhiteName = "ChessEngine",
            BlackName = "Stockfish 19",
        };
        outcome.MoveStats.Add(Move(white: true, engineA: true, book: true,
            depth: 0, nodes: 1, timeMs: 0, ttHits: 0, ttAvailable: false,
            status: "Book"));

        string text = MatchReport.FormatGameStatistics(outcome);

        Assert.Contains("Moves searched: 0", text);
        Assert.Contains("Average depth: n/a", text);
        Assert.Contains("Average nodes/move: n/a", text);
        Assert.Contains("Average search time/move: n/a ms", text);
        Assert.Contains("NPS: n/a", text);
        Assert.Contains("Statuses: none", text);
    }

    [Fact]
    public void FormatMatchStatistics_ShowsTotalsAndMissingOpponentTTData()
    {
        var result = new MatchResult
        {
            EngineAName = "ChessEngine",
            EngineBName = "Stockfish 19",
            EngineAStats = SearchStatsAccumulator.Summarize(new[]
            {
                Move(white: true, engineA: true, book: false, depth: 6, nodes: 1_000,
                    timeMs: 100, ttHits: 42, ttAvailable: true, status: "Completed"),
            }),
            EngineBStats = SearchStatsAccumulator.Summarize(new[]
            {
                Move(white: false, engineA: false, book: false, depth: 20, nodes: 2_000,
                    timeMs: 200, ttHits: 0, ttAvailable: false, status: "Completed"),
            }),
        };

        string text = MatchReport.FormatMatchStatistics(result);

        Assert.Contains("=== Match Search Statistics ===", text);
        Assert.Contains("ChessEngine:", text);
        Assert.Contains("Total nodes: 1,000", text);
        Assert.Contains("NPS: 10,000", text);
        Assert.Contains("TT hits: 42", text);
        Assert.Contains("Stockfish 19:", text);
        Assert.Contains("Total nodes: 2,000", text);
        Assert.Contains("TT hits: n/a (not reported)", text);
        Assert.Contains("Book moves: unknown (engine does not report book usage)", text);
    }

    [Fact]
    public void FormatMatchStatistics_ShowsDepthSamplesAndSelDepth()
    {
        var result = new MatchResult
        {
            EngineAName = "ChessEngine",
            EngineBName = "Stockfish 19",
            EngineAStats = SearchStatsAccumulator.Summarize(new[]
            {
                Move(white: true, engineA: true, book: false, depth: 5, nodes: 100,
                    timeMs: 10, ttHits: 1, ttAvailable: true, status: "Completed",
                    selDepth: 9, requestedDepth: 5),
                Move(white: true, engineA: true, book: false, depth: 5, nodes: 100,
                    timeMs: 10, ttHits: 1, ttAvailable: true, status: "Completed",
                    selDepth: 11, requestedDepth: 5),
                // Terminal/draw root: recorded for diagnostics but not a depth sample.
                Move(white: false, engineA: true, book: false, depth: 0, nodes: 0,
                    timeMs: 0, ttHits: 0, ttAvailable: false, status: "Draw"),
            }),
            EngineBStats = SearchStatsAccumulator.Summarize(Array.Empty<MatchMoveStats>()),
        };

        string text = MatchReport.FormatMatchStatistics(result);

        Assert.Contains("Moves searched: 2", text);
        Assert.Contains("No completed depth: 1", text);
        Assert.Contains("Average depth: 5.0", text);
        Assert.Contains("Reached requested depth: 2/2", text);
        Assert.Contains("Average seldepth: 10.0 (max 11)", text);
        Assert.Contains("Average seldepth: n/a (not reported)", text);
    }

    [Fact]
    public void FormatMatchStatistics_ClockSearch_DoesNotReportRequestedDepth()
    {
        var result = new MatchResult
        {
            EngineAName = "ChessEngine",
            EngineBName = "Stockfish 19",
            EngineAStats = SearchStatsAccumulator.Summarize(new[]
            {
                Move(white: true, engineA: true, book: false, depth: 8, nodes: 100,
                    timeMs: 10, ttHits: 1, ttAvailable: true, status: "Interrupted"),
            }),
            EngineBStats = SearchStatsAccumulator.Summarize(Array.Empty<MatchMoveStats>()),
        };

        string text = MatchReport.FormatMatchStatistics(result);

        Assert.Contains("Reached requested depth: n/a (no requested depth)", text);
        Assert.Contains("Below requested depth: n/a (no requested depth)", text);
    }

    private static MatchMoveStats Move(bool white, bool engineA, bool book,
        int depth, long nodes, double timeMs, long ttHits, bool ttAvailable,
        string status, int selDepth = 0, int requestedDepth = 0) => new()
    {
        WhiteToMove = white,
        IsEngineA = engineA,
        IsBookMove = book,
        CompletedDepth = depth,
        SelDepth = selDepth,
        RequestedDepth = requestedDepth,
        Nodes = nodes,
        SearchTimeMs = timeMs,
        ElapsedMs = timeMs,
        TThits = ttHits,
        TTHitsAvailable = ttAvailable,
        StatisticsBlockAvailable = ttAvailable || status == "Book",
        Status = status,
    };
}

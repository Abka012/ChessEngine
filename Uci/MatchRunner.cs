using System.Diagnostics;
using ChessEngine.Pgn;

/// <summary>
/// Result of a match: win/draw counts, score, Elo estimate, and confidence interval.
/// </summary>
public sealed class MatchResult
{
    public string EngineAName = "";
    public string EngineBName = "";

    public int EngineAWins;
    public int EngineBWins;
    public int Draws;
    public int TotalGames;

    public double EngineAScore => EngineAWins + 0.5 * Draws;
    public double EngineBScore => EngineBWins + 0.5 * Draws;

    public double EngineAPercent => TotalGames > 0 ? 100.0 * EngineAScore / TotalGames : 0;

    /// <summary>SPRT state for the match, when SPRT early stopping is enabled.</summary>
    public SprtResult? Sprt { get; set; }

    /// <summary>Elo of Engine A relative to Engine B.</summary>
    public double EloEstimate
    {
        get
        {
            if (TotalGames == 0) return 0;
            double score = EngineAScore / TotalGames;
            score = Math.Clamp(score, 1e-9, 1.0 - 1e-9);
            return 400.0 * Math.Log10(score / (1.0 - score));
        }
    }

    /// <summary>Minimum number of games for a reliable Elo estimate.</summary>
    public const int MinGamesForElo = 10;

    /// <summary>Whether the Elo estimate is based on enough games to be meaningful.</summary>
    public bool EloIsReliable => TotalGames >= MinGamesForElo;

    /// <summary>
    /// Whether the score permits a finite Elo estimate. A shutout (0 or 100%)
    /// has no finite rating difference; reporting a clamp such as -3600 would
    /// look like a measurement rather than the mathematical limit it is.
    /// </summary>
    public bool EloIsDefined => TotalGames > 0 &&
        EngineAScore > 0 && EngineAScore < TotalGames;

    /// <summary>Approximate 95% confidence half-width on the Elo estimate.</summary>
    public double EloConfidenceInterval
    {
        get
        {
            if (TotalGames == 0) return 0;
            double p = Math.Clamp(EngineAScore / TotalGames, 1e-9, 1.0 - 1e-9);
            double se = Math.Sqrt(p * (1.0 - p) / TotalGames);
            double lo = Math.Clamp(p - 1.96 * se, 0.0, 1.0);
            double hi = Math.Clamp(p + 1.96 * se, 0.0, 1.0);
            if (lo <= 0.0 || hi >= 1.0) return double.NaN;
            double eloLo = 400.0 * Math.Log10(lo / (1.0 - lo));
            double eloHi = 400.0 * Math.Log10(hi / (1.0 - hi));
            return Math.Max(Math.Abs(EloEstimate - eloLo), Math.Abs(eloHi - EloEstimate));
        }
    }

    /// <summary>Average search depth completed by Engine A.</summary>
    public double EngineAAvgDepth { get; set; }
    /// <summary>Average search depth completed by Engine B.</summary>
    public double EngineBAvgDepth { get; set; }
    /// <summary>Average nodes searched by Engine A.</summary>
    public double EngineAAvgNodes { get; set; }
    /// <summary>Average nodes searched by Engine B.</summary>
    public double EngineBAvgNodes { get; set; }
    /// <summary>Average NPS of Engine A.</summary>
    public double EngineAAvgNps { get; set; }
    /// <summary>Average NPS of Engine B.</summary>
    public double EngineBAvgNps { get; set; }
    /// <summary>Average search time (ms) of Engine A.</summary>
    public double EngineAAvgTimeMs { get; set; }
    /// <summary>Average search time (ms) of Engine B.</summary>
    public double EngineBAvgTimeMs { get; set; }
    /// <summary>Average TT hits of Engine A.</summary>
    public double EngineAAvgTTHits { get; set; }
    /// <summary>Average TT hits of Engine B.</summary>
    public double EngineBAvgTTHits { get; set; }

    /// <summary>Number of book moves played by Engine A (excluded from search averages).</summary>
    public int EngineABookMoves { get; set; }
    /// <summary>Number of book moves played by Engine B (excluded from search averages).</summary>
    public int EngineBBookMoves { get; set; }

    /// <summary>Aggregated search statistics for Engine A.</summary>
    public SearchStatsSummary EngineAStats { get; set; } = new();
    /// <summary>Aggregated search statistics for Engine B.</summary>
    public SearchStatsSummary EngineBStats { get; set; } = new();

    /// <summary>Per-move diagnostics from every game in the match.</summary>
    public List<MatchMoveStats> MoveStats { get; } = new();
}

/// <summary>
/// Match time control mode: fixed depth, fixed move time, or clock-based.
/// </summary>
public enum MatchMode
{
    FixedDepth,
    MoveTime,
    Clock,
}

/// <summary>
/// Configuration for a match against Stockfish (or another UCI engine).
/// </summary>
public sealed class MatchConfig
{
    public MatchMode Mode { get; set; } = MatchMode.FixedDepth;
    public int Depth { get; set; } = 5;
    public int MoveTimeMs { get; set; } = 1000;
    public int ClockBaseMs { get; set; } = 300_000;
    public int ClockIncrementMs { get; set; } = 0;

    /// <summary>
    /// Safety margin (in milliseconds) subtracted from the time each engine is
    /// willing to spend. The same value is sent to both engines so they receive
    /// equivalent match-level clock conditions.
    /// </summary>
    public int MoveOverheadMs { get; set; } = 10;

    /// <summary>
    /// Time-allocation parameters sent to our engine for clock matches. The
    /// defaults are a starting point and can be overridden per match.
    /// </summary>
    public TimeManagementOptions TimeManagement { get; set; } = new();

    public int Games { get; set; } = 2;
    public bool SwapColors { get; set; } = true;
    public int Concurrency { get; set; } = 1;
    public int MoveCap { get; set; } = 250;
    public string EnginePath { get; set; } = "chess-engine";
    public string EngineArgs { get; set; } = "--uci";

    /// <summary>
    /// Opponent executable. Null means Stockfish (resolved from the usual
    /// locations); set this to run an A/B match between two engine builds.
    /// </summary>
    public string? OpponentPath { get; set; }

    /// <summary>Opponent command-line arguments (defaults to --uci).</summary>
    public string? OpponentArgs { get; set; }

    public int OurHashMB { get; set; } = 16;
    public int StockfishHashMB { get; set; } = 16;

    /// <summary>Enable our engine's opening book during the match.</summary>
    public bool UseOpeningBook { get; set; } = true;

    /// <summary>Optional seed for reproducible opening book selection.</summary>
    public int? BookSeed { get; set; }

    /// <summary>Maximum ply at which the opening book is consulted.</summary>
    public int BookMaxPly { get; set; } = 30;

    /// <summary>Opening book selection variety (0=highest weight, 1=fully weighted random).</summary>
    public double BookVariety { get; set; } = 0.3;

    /// <summary>Print each game's FEN/PGN while the match runs.</summary>
    public bool PrintGames { get; set; } = true;

    /// <summary>Print one diagnostic line per played move.</summary>
    public bool PrintMoveStats { get; set; }

    /// <summary>Stop the match when the SPRT reaches a decision.</summary>
    public bool UseSprt { get; set; }

    /// <summary>Minimum games before SPRT can stop the match.</summary>
    public int MinGames { get; set; } = 10;

    public SprtSettings Sprt { get; set; } = new();

    /// <summary>
    /// Opening FENs to start games from. When null, the built-in balanced
    /// opening set is used.
    /// </summary>
    public IReadOnlyList<string>? Openings { get; set; }

    /// <summary>How openings are assigned across games.</summary>
    public OpeningScheduleMode OpeningMode { get; set; } = OpeningScheduleMode.Variety;

    /// <summary>
    /// Optional seed for reproducible opening schedules. Null uses a fresh
    /// random schedule for each match.
    /// </summary>
    public int? OpeningSeed { get; set; }
}

public static class MatchRunner
{
    /// <summary>
    /// Balanced opening positions (six plies) used to diversify match games.
    /// Playing from the initial position every time would produce identical
    /// games when both engines are deterministic.
    /// </summary>
    internal static readonly string[] DefaultOpenings =
    {
        "r1bqkbnr/pppp1ppp/2n5/8/3pP3/5N2/PPP2PPP/RNBQKB1R w KQkq - 0 4",
        "r1bqkbnr/1ppp1ppp/p1n5/1B2p3/4P3/5N2/PPPP1PPP/RNBQK2R w KQkq - 0 4",
        "r1bqk1nr/pppp1ppp/2n5/2b1p3/2B1P3/5N2/PPPP1PPP/RNBQK2R w KQkq - 4 4",
        "rnbqkb1r/ppp2ppp/4pn2/3p4/2PP4/5N2/PP2PPPP/RNBQKB1R w KQkq - 2 4",
        "rnbqk2r/ppppppbp/5np1/8/2PP4/2N5/PP2PPPP/R1BQKBNR w KQkq - 2 4",
        "rnbqkbnr/ppp1pppp/8/8/8/2N5/PPPP1PPP/R1BQKBNR w KQkq - 2 4",
        "rnbqkbnr/pp2pppp/2p5/8/3Pp3/2N5/PPP2PPP/R1BQKBNR w KQkq - 0 4",
        "rnb1kbnr/ppp1pppp/8/q7/8/2N5/PPPP1PPP/R1BQKBNR w KQkq - 2 4",
        "rnbqkb1r/ppp2ppp/4pn2/3p4/3P1B2/5N2/PPP1PPPP/RN1QKB1R w KQkq - 0 4",
        "rnbqkb1r/ppp2ppp/3p1n2/4N3/4P3/8/PPPP1PPP/RNBQKB1R w KQkq - 0 4",
        "rnbqkbnr/pppp1p1p/8/6p1/4Pp2/5N2/PPPP2PP/RNBQKB1R w KQkq - 0 4",
        "rnbqkb1r/pppp2pp/4pn2/5p2/3P4/6P1/PPP1PPBP/RNBQK1NR w KQkq - 0 4",
        "rnbqkb1r/ppp2ppp/5n2/3pp3/2P5/2N3P1/PP1PPP1P/R1BQKBNR w KQkq e6 0 4",
        "r1bqkbnr/pppp1ppp/2n5/8/3pP3/5N2/PPP2PPP/RNBQKB1R w KQkq - 0 4",
        "rnbqkb1r/ppp2ppp/4pn2/3p4/2PP4/5N2/PP2PPPP/RNBQKB1R w KQkq - 2 4",
        "rnbqkb1r/pp2pppp/2p2n2/3p4/2PP4/5N2/PP2PPPP/RNBQKB1R w KQkq - 2 4",
    };

    /// <summary>
    /// UCI move sequences that lead to each <see cref="DefaultOpenings"/> position,
    /// in the same order. Empty when the move sequence is not known; in that
    /// case the PGN exporter falls back to FEN-based move numbering.
    /// </summary>
    /// <summary>
    /// UCI move sequences that lead to each <see cref="DefaultOpenings"/> position,
    /// in the same order. Null when the sequence cannot be verified against its
    /// FEN; in that case the PGN exporter falls back to FEN-based numbering.
    ///
    /// Every non-null sequence is validated by
    /// <see cref="AllDefaultOpeningHistoriesMatchTheirFens"/> to replay from
    /// <see cref="Fen.Initial"/> to exactly its opening FEN (piece placement,
    /// side to move, castling rights, en passant square, halfmove clock, and
    /// fullmove number).
    /// </summary>
    internal static readonly IReadOnlyList<string>?[] DefaultOpeningMoves =
    {
        // 0: Scotch Game: 1.e4 e5 2.Nf3 Nc6 3.d4 exd4 4.Nxd4
        new[] { "e2e4", "e7e5", "g1f3", "b8c6", "d2d4", "e5d4" },
        // 1: Ruy Lopez: 1.e4 e5 2.Nf3 Nc6 3.Bb5 a6
        new[] { "e2e4", "e7e5", "g1f3", "b8c6", "f1b5", "a7a6" },
        // 2: Italian Game: 1.e4 e5 2.Nf3 Nc6 3.Bc4 Bc5
        new[] { "e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "f8c5" },
        // 3: Queen's Gambit Declined: 1.d4 d5 2.c4 e6 3.Nf3 Nf6
        new[] { "d2d4", "d7d5", "c2c4", "e7e6", "g1f3", "g8f6" },
        // 4: King's Indian: 1.d4 Nf6 2.c4 g6 3.Nc3 Bg7
        new[] { "d2d4", "g8f6", "c2c4", "g7g6", "b1c3", "f8g7" },
        // 5: Scandinavian: 1.e4 d5 2.exd5 Qxd5 3.Nc3 Qd8
        new[] { "e2e4", "d7d5", "e4d5", "d8d5", "b1c3", "d5d8" },
        // 6: Caro-Kann: 1.e4 c6 2.d4 d5 3.Nc3 dxe4 4.Nxe4
        new[] { "e2e4", "c7c6", "d2d4", "d7d5", "b1c3", "d5e4" },
        // 7: Scandinavian: 1.e4 d5 2.exd5 Qxd5 3.Nc3 Qa5
        new[] { "e2e4", "d7d5", "e4d5", "d8d5", "b1c3", "d5a5" },
        // 8: Queen's Pawn: 1.d4 d5 2.Nf3 Nf6 3.Bf4 e6
        new[] { "d2d4", "d7d5", "g1f3", "g8f6", "c1f4", "e7e6" },
        // 9: Petrov: 1.e4 e5 2.Nf3 Nf6 3.Nxe5 d6
        new[] { "e2e4", "e7e5", "g1f3", "g8f6", "f3e5", "d7d6" },
        // 10: King's Gambit: 1.e4 e5 2.f4 g5 3.Nf3 exf4
        new[] { "e2e4", "e7e5", "f2f4", "g7g5", "g1f3", "e5f4" },
        // 11: Dutch: 1.d4 f5 2.g3 Nf6 3.Bg2 e6
        new[] { "d2d4", "f7f5", "g2g3", "g8f6", "f1g2", "e7e6" },
        // 12: English: 1.c4 d5 2.Nc3 Nf6 3.g3 e5
        new[] { "c2c4", "d7d5", "b1c3", "g8f6", "g2g3", "e7e5" },
        // 13: Scotch Game (same as 0)
        new[] { "e2e4", "e7e5", "g1f3", "b8c6", "d2d4", "e5d4" },
        // 14: Queen's Gambit: 1.d4 d5 2.c4 e6 3.Nf3 Nf6
        new[] { "d2d4", "d7d5", "c2c4", "e7e6", "g1f3", "g8f6" },
        // 15: Slav: 1.d4 d5 2.c4 c6 3.Nf3 Nf6
        new[] { "d2d4", "d7d5", "c2c4", "c7c6", "g1f3", "g8f6" },
    };

    /// <summary>
    /// Plays a match between our engine and Stockfish using the UCI protocol.
    /// Both engines are launched as subprocesses. Supports concurrent games,
    /// color swapping, adjudication, and Elo estimation.
    /// </summary>
    /// <param name="config">Match configuration.</param>
    /// <returns>Match result with wins, draws, score, and Elo estimate.</returns>
    public static MatchResult Run(MatchConfig config)
    {
        string opponentPath = string.IsNullOrWhiteSpace(config.OpponentPath)
            ? ResolveStockfish()
            : ResolveEnginePath(config.OpponentPath);
        string? opponentArgs = config.OpponentArgs
            ?? (string.IsNullOrWhiteSpace(config.OpponentPath) ? null : "--uci");
        string enginePath = ResolveEnginePath(config.EnginePath);

        var result = new MatchResult
        {
            EngineAName = "My Engine",
            EngineBName = string.IsNullOrWhiteSpace(config.OpponentPath) ? "Stockfish" : "Opponent",
        };

        List<PlannedGame> games = OpeningSchedule.Build(config);

        var lockObj = new object();
        int completed = 0;

        using var cts = new CancellationTokenSource();

        try
        {
            Parallel.ForEach(games,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Max(1, config.Concurrency),
                    CancellationToken = cts.Token,
                },
                game =>
                {
                    var outcome = PlayGame(
                        enginePath, config.EngineArgs, config.OurHashMB,
                        opponentPath, opponentArgs, config.StockfishHashMB,
                        config.Mode, config.Depth, config.MoveTimeMs,
                        config.ClockBaseMs, config.ClockIncrementMs,
                        config.MoveOverheadMs, config.TimeManagement,
                        config.UseOpeningBook,
                        config.OpeningSeed is { } seed ? unchecked(seed + game.Index) : null,
                        config.BookMaxPly,
                        config.BookVariety,
                        config.MoveCap, game.EngineAWhite, game.StartFen, game.OpeningMoves, game.Index);

                    lock (lockObj)
                    {
                        if (cts.IsCancellationRequested)
                            return;

                        result.TotalGames++;
                        int completedNow = ++completed;
                        Console.WriteLine($"  Game {completedNow}/{config.Games}: {outcome.ResultString} " +
                            $"({outcome.WhiteName} vs {outcome.BlackName})");

                        Console.Write(MatchReport.FormatGameStatistics(outcome));

                        if (config.PrintGames)
                        {
                            Console.WriteLine($"  FEN: {outcome.FinalFen}");

                            try
                            {
                                Console.WriteLine(PgnWriter.WriteGame(
                                    outcome.WhiteName,
                                    outcome.BlackName,
                                    outcome.Result,
                                    outcome.Moves,
                                    outcome.StartFen,
                                    outcome.FullMoveHistory));
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"  PGN generation failed: {ex.Message}");
                            }

                            if (!string.IsNullOrEmpty(outcome.Reason))
                                Console.WriteLine($"  Reason: {outcome.Reason}");
                        }

                        if (config.PrintMoveStats)
                        {
                            foreach (MatchMoveStats move in outcome.MoveStats)
                                PrintMoveStats(move);
                        }

                        // Record the outcome and aggregate every non-book move,
                        // not just the last move of the game.
                        if (game.EngineAWhite)
                        {
                            result.EngineAName = outcome.WhiteName;
                            result.EngineBName = outcome.BlackName;
                            if (outcome.WhiteWin) result.EngineAWins++;
                            else if (outcome.Draw) result.Draws++;
                            else result.EngineBWins++;
                        }
                        else
                        {
                            result.EngineAName = outcome.BlackName;
                            result.EngineBName = outcome.WhiteName;
                            if (outcome.BlackWin) result.EngineAWins++;
                            else if (outcome.Draw) result.Draws++;
                            else result.EngineBWins++;
                        }

                        result.MoveStats.AddRange(outcome.MoveStats);

                        UpdateSprt(result, config, cts, force: false);
                    }
                });
        }
        catch (OperationCanceledException)
        {
            // SPRT reached a decision; results collected so far are final.
        }

        if (config.UseSprt)
            UpdateSprt(result, config, cts, force: true);

        ComputeAverageStats(result);
        return result;
    }

    /// <summary>
    /// Aggregate search statistics over every non-book move in the match.
    /// Book moves are counted separately and excluded from depth/nodes/NPS/time
    /// averages. This is internal so it can be tested without launching an
    /// engine process.
    /// </summary>
    internal static void ComputeAverageStats(MatchResult result)
    {
        result.EngineAStats = SearchStatsAccumulator.Summarize(
            result.MoveStats.Where(move => move.IsEngineA));
        result.EngineBStats = SearchStatsAccumulator.Summarize(
            result.MoveStats.Where(move => !move.IsEngineA));

        result.EngineABookMoves = result.EngineAStats.BookMoves;
        result.EngineBBookMoves = result.EngineBStats.BookMoves;

        if (result.EngineAStats.SearchedMoves > 0)
        {
            result.EngineAAvgDepth = result.EngineAStats.AverageCompletedDepth;
            result.EngineAAvgNodes = result.EngineAStats.AverageNodesPerMove;
            // NPS = total nodes / total time (not average of per-game NPS).
            result.EngineAAvgNps = result.EngineAStats.Nps;
            result.EngineAAvgTimeMs = result.EngineAStats.AverageSearchTimeMs;
            result.EngineAAvgTTHits = result.EngineAStats.AverageTTHitsPerMove;
        }
        if (result.EngineBStats.SearchedMoves > 0)
        {
            result.EngineBAvgDepth = result.EngineBStats.AverageCompletedDepth;
            result.EngineBAvgNodes = result.EngineBStats.AverageNodesPerMove;
            result.EngineBAvgNps = result.EngineBStats.Nps;
            result.EngineBAvgTimeMs = result.EngineBStats.AverageSearchTimeMs;
            result.EngineBAvgTTHits = result.EngineBStats.AverageTTHitsPerMove;
        }
    }

    /// <summary>
    /// Depth target to record for a move. Clock and move-time searches have no
    /// requested depth (the engine's internal maximum is only a safety cap), so
    /// reporting it as a target would make every move look like it fell short.
    /// </summary>
    internal static int RequestedDepthFor(MatchMode mode, int configuredDepth,
        int engineRequestedDepth)
    {
        if (mode != MatchMode.FixedDepth)
            return 0;

        return engineRequestedDepth > 0 ? engineRequestedDepth : configuredDepth;
    }

    private static void PrintMoveStats(MatchMoveStats move)
    {
        string moveNumber = move.WhiteToMove
            ? $"{move.MoveNumber}."
            : $"{move.MoveNumber}...";
        string clock = move.ClockBeforeMs is int before && move.ClockAfterMs is int after
            ? $" clock {before}->{after}ms"
            : "";
        string depth = move.RequestedDepth > 0
            ? $"depth {move.CompletedDepth}/{move.RequestedDepth}"
            : $"depth {move.CompletedDepth}";
        Console.WriteLine(
            $"    {moveNumber,-5} {move.Side,-5} {move.EngineName}: {move.MoveUci} " +
            $"{depth} " +
            $"seldepth {move.SelDepth} nodes {move.Nodes} " +
            $"time {move.ElapsedMs:F2}ms search {move.SearchTimeMs:F2}ms nps {move.Nps} " +
            $"tt {move.TThits} status {move.Status} book={move.IsBookMove}{clock}");
    }

    private static void UpdateSprt(MatchResult result, MatchConfig config,
                                   CancellationTokenSource cts, bool force)
    {
        if (!config.UseSprt || (!force && result.TotalGames < config.MinGames))
            return;

        var sprt = Sprt.Evaluate(result.EngineAWins, result.Draws, result.EngineBWins,
            config.Sprt);
        result.Sprt = sprt;

        if (sprt.Finished)
        {
            if (!force)
            {
                Console.WriteLine(
                    $"  SPRT decision after {sprt.Games} games: " +
                    $"LLR {sprt.Llr:F2} (bounds {sprt.LowerBound:F2}..{sprt.UpperBound:F2}) " +
                    (sprt.AcceptAlternative ? "accept H1" : "accept H0"));
            }
            cts.Cancel();
        }
    }

    private static string ResolveStockfish()
    {
        string? env = Environment.GetEnvironmentVariable("CHESS_ENGINE_STOCKFISH");
        if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;

        string defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local", "opt", "stockfish");
        if (Directory.Exists(defaultDir))
        {
            foreach (string name in new[]
            {
                "stockfish-linux-x86-64-universal",
                "stockfish-linux-x86-64-avx2",
                "stockfish",
                "stockfish-ubuntu-x86-64-avx2",
            })
            {
                string candidate = Path.Combine(defaultDir, name);
                if (File.Exists(candidate)) return candidate;
            }
        }

        throw new FileNotFoundException(
            "Stockfish not found. Set CHESS_ENGINE_STOCKFISH or place it at ~/.local/opt/stockfish/");
    }

    private static string ResolveEnginePath(string enginePath)
    {
        if (File.Exists(enginePath)) return enginePath;
        string beside = Path.Combine(AppContext.BaseDirectory, enginePath);
        if (File.Exists(beside)) return beside;
        return enginePath;
    }

    /// <summary>
    /// Replays <paramref name="history"/> from <see cref="Fen.Initial"/> and
    /// compares the resulting position against <paramref name="expectedFen"/>
    /// (all FEN fields: placement, side to move, castling rights, en passant
    /// square, halfmove clock, fullmove number).
    /// </summary>
    /// <returns>null if the history reproduces the expected FEN exactly; a
    /// human-readable mismatch description otherwise.</returns>
    /// <summary>
    /// Replays <paramref name="history"/> from <see cref="Fen.Initial"/> and
    /// compares the resulting position against <paramref name="expectedFen"/>
    /// (all FEN fields: placement, side to move, castling rights, en passant
    /// square, halfmove clock, fullmove number).
    /// </summary>
    /// <returns>null if the history reproduces the expected FEN exactly; a
    /// human-readable mismatch description otherwise.</returns>
    internal static string? ValidateOpeningHistory(List<string> history, string expectedFen)
    {
        try
        {
            Position pos = Fen.Parse(Fen.Initial);
            for (int i = 0; i < history.Count; i++)
            {
                if (!Move.TryFromUci(history[i], pos, out Move move))
                    return $"illegal move {history[i]} at ply {i} ({Fen.Write(pos)})";
                pos.MakeMove(move);
            }

            string actual = Fen.Write(pos);
            if (actual == expectedFen)
                return null;

            // Find the first differing FEN field for a concise diagnostic.
            string[] actualFields = actual.Split(' ');
            string[] expectedFields = expectedFen.Split(' ');
            string[] fieldNames = { "placement", "side to move", "castling", "en passant", "halfmove", "fullmove" };
            for (int f = 0; f < Math.Min(actualFields.Length, expectedFields.Length); f++)
            {
                if (actualFields[f] != expectedFields[f])
                    return $"field {fieldNames[f]} differs: expected {expectedFields[f]}, actual {actualFields[f]}";
            }
            return $"FEN mismatch: expected {expectedFen}, actual {actual}";
        }
        catch (Exception ex)
        {
            return $"exception replaying history: {ex.Message}";
        }
    }

    private static void ConfigureEngine(UciEngine engine, int hashMB, int overheadMs,
        TimeManagementOptions timeManagement, bool useOpeningBook,
        int? bookSeed, int bookMaxPly, double bookVariety)
    {
        // Hash and move overhead are standard UCI options. Both engines receive
        // the same overhead so their clock conditions are equivalent.
        engine.SetOption("Hash", hashMB.ToString());
        engine.SetOption("Threads", "1");
        engine.SetOption("Move Overhead", overheadMs.ToString());

        // Our custom time-management and book options are only meaningful for
        // our engine; do not send them to Stockfish or other opponents.
        if (engine.EngineName.Equals("ChessEngine", StringComparison.OrdinalIgnoreCase))
        {
            engine.SetOption("Time Horizon", Math.Max(1, timeManagement.HorizonMoves).ToString());
            engine.SetOption("Time Fraction",
                Math.Clamp((int)Math.Round(timeManagement.MaxTimeFraction * 100), 1, 100).ToString());
            engine.SetOption("Hard Time Multiplier",
                Math.Clamp((int)Math.Round(timeManagement.HardMultiplier * 100), 100, 500).ToString());
            engine.SetOption("Increment Fraction",
                Math.Clamp((int)Math.Round(timeManagement.IncrementFraction * 100), 0, 100).ToString());
            engine.SetOption("Min Think Time", Math.Max(0, timeManagement.MinThinkMs).ToString());
            engine.SetOption("Opening Book", useOpeningBook ? "true" : "false");
            engine.SetOption("Search Statistics", "true");

            // Book seed 0 means random; positive values are reproducible.
            if (bookSeed is int seed && seed > 0)
                engine.SetOption("Book Seed", seed.ToString());
            engine.SetOption("Book Max Ply", Math.Max(0, bookMaxPly).ToString());
            engine.SetOption("Book Variety",
                Math.Clamp((int)Math.Round(bookVariety * 10), 0, 10).ToString());
        }

        engine.IsReadySync();
    }

    private static MatchGameOutcome PlayGame(
        string enginePath, string engineArgs, int ourHashMB,
        string opponentPath, string? opponentArgs, int opponentHashMB,
        MatchMode mode, int depth, int moveTimeMs,
        int clockBaseMs, int clockIncrementMs, int moveOverheadMs,
        TimeManagementOptions timeManagement, bool useOpeningBook,
        int? bookSeed, int bookMaxPly, double bookVariety,
        int moveCap, bool engineAWhite, string startFen, string[]? openingMoves, int gameIndex)
    {
        var outcome = new MatchGameOutcome
        {
            WhiteName = engineAWhite ? "My Engine" : "Opponent",
            BlackName = engineAWhite ? "Opponent" : "My Engine",
            StartFen = startFen,
        };

        // Validate the opening history replays to exactly the starting FEN.
        // If it doesn't (e.g. wrong move count or illegal moves), fall back to
        // FEN-based PGN generation rather than producing an invalid PGN.
        if (openingMoves is not null && openingMoves.Length > 0)
        {
            var history = new List<string>(openingMoves);
            string? mismatch = ValidateOpeningHistory(history, startFen);
            if (mismatch is not null)
            {
                Console.WriteLine(
                    $"  Warning: opening history does not match start FEN \"{startFen}\": {mismatch} " +
                    $"— falling back to FEN-based PGN numbering.");
                history.Clear();
            }
            outcome.FullMoveHistory = history;
        }
        else
        {
            outcome.FullMoveHistory = new();
        }

        using var engineA = new UciEngine(enginePath, engineArgs);
        using var engineB = new UciEngine(opponentPath, opponentArgs);

        int overheadMs = Math.Max(0, moveOverheadMs);

        engineA.Uci();
        engineA.ExpectSearchStatistics =
            engineA.EngineName.Equals("ChessEngine", StringComparison.OrdinalIgnoreCase);
        ConfigureEngine(engineA, ourHashMB, overheadMs, timeManagement, useOpeningBook,
            bookSeed, bookMaxPly, bookVariety);

        engineB.Uci();
        engineB.ExpectSearchStatistics =
            engineB.EngineName.Equals("ChessEngine", StringComparison.OrdinalIgnoreCase);
        ConfigureEngine(engineB, opponentHashMB, overheadMs, timeManagement, useOpeningBook,
            bookSeed, bookMaxPly, bookVariety);

        outcome.WhiteName = engineAWhite
            ? (engineA.EngineName.Length > 0 ? engineA.EngineName : "My Engine")
            : (engineB.EngineName.Length > 0 ? engineB.EngineName : "Stockfish");
        outcome.BlackName = engineAWhite
            ? (engineB.EngineName.Length > 0 ? engineB.EngineName : "Stockfish")
            : (engineA.EngineName.Length > 0 ? engineA.EngineName : "My Engine");

        Position pos = Fen.Parse(startFen);
        MatchClock? clock = mode == MatchMode.Clock
            ? new MatchClock(clockBaseMs, clockIncrementMs)
            : null;

        // Honor color swap: pick which engine actually plays White / Black.
        UciEngine whiteEngine = engineAWhite ? engineA : engineB;
        UciEngine blackEngine = engineAWhite ? engineB : engineA;

        var repetition = new Dictionary<ulong, int>();
        MatchAdjudicator.RecordRepetition(repetition, pos);

        for (int ply = 0; ply < moveCap * 2; ply++)
        {
            bool whiteToMove = pos.WhiteToMove;
            UciEngine engine = whiteToMove ? whiteEngine : blackEngine;
            bool movingIsEngineA = ReferenceEquals(engine, engineA);
            int moveNumber = pos.FullmoveNumber;

            int? clockBeforeMs = clock?.Remaining(whiteToMove);
            GoClockFields fields = clock?.GoFields() ?? default;

            var moveStats = new UciEngine.SearchStats();
            var moveTimer = Stopwatch.StartNew();

            // Every completed or failed attempt gets a diagnostic record so the
            // match log never silently drops a move.
            void RecordMove(string uci, string status, double elapsedMs,
                int? clockAfterMs, bool isBookMove, bool flagged)
            {
                int requested = RequestedDepthFor(mode, depth, moveStats.RequestedDepth);
                int completed = moveStats.CompletedDepth >= 0
                    ? moveStats.CompletedDepth
                    : moveStats.Depth;
                long nps = moveStats.Nps > 0
                    ? moveStats.Nps
                    : (elapsedMs > 0
                        ? (long)(moveStats.Nodes / (elapsedMs / 1000.0))
                        : 0);
                outcome.MoveStats.Add(new MatchMoveStats
                {
                    MoveNumber = moveNumber,
                    WhiteToMove = whiteToMove,
                    IsEngineA = movingIsEngineA,
                    EngineName = engine.EngineName,
                    MoveUci = uci,
                    RequestedDepth = requested,
                    CompletedDepth = completed,
                    SelDepth = moveStats.SelDepth,
                    Nodes = moveStats.Nodes,
                    ElapsedMs = elapsedMs,
                    SearchTimeMs = moveStats.TimeMs,
                    Nps = nps,
                    TThits = moveStats.TThits,
                    TTHitsAvailable = moveStats.HasStatisticsBlock,
                    StatisticsBlockAvailable = moveStats.HasStatisticsBlock,
                    Status = status,
                    ClockBeforeMs = clockBeforeMs,
                    ClockAfterMs = clockAfterMs,
                    IsBookMove = isBookMove,
                    Flagged = flagged,
                });
            }

            string bestmoveLine;
            try
            {
                bestmoveLine = engine.Go(startFen,
                    depth: mode == MatchMode.FixedDepth ? depth : null,
                    movetime: mode == MatchMode.MoveTime ? moveTimeMs : null,
                    wtime: clock is not null ? fields.Wtime : null,
                    btime: clock is not null ? fields.Btime : null,
                    winc: clock is not null ? fields.Winc : null,
                    binc: clock is not null ? fields.Binc : null,
                    stats: moveStats,
                    moves: outcome.Moves,
                    whiteToMove: whiteToMove,
                    timeOptions: timeManagement);
            }
            catch (Exception ex)
            {
                moveTimer.Stop();
                // Engine failed to respond (timeout/crash) — opponent wins, but
                // keep the diagnostics that arrived before the failure.
                RecordMove("", ex is TimeoutException ? "Timeout" : "Engine error",
                    moveTimer.Elapsed.TotalMilliseconds, clockBeforeMs, false, false);
                string result = whiteToMove ? "0-1" : "1-0";
                MatchAdjudicator.RecordFinish(outcome, result, pos, ply, $"engine error: {ex.Message}");
                return outcome;
            }
            finally
            {
                moveTimer.Stop();
            }

            double elapsedMs = moveStats.WallTimeMs > 0
                ? moveStats.WallTimeMs
                : moveTimer.Elapsed.TotalMilliseconds;

            string[] parts = bestmoveLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string moveUci = parts.Length > 0 ? parts[0] : "0000";

            Move move;
            if (!Move.TryFromUci(moveUci, pos, out move))
            {
                // A terminal root reports bestmove 0000 with a terminal status;
                // adjudicate it instead of treating it as an illegal move.
                string? terminalNow = MatchAdjudicator.CheckTerminal(pos, repetition);
                if (moveUci == "0000" && terminalNow is not null)
                {
                    RecordMove(moveUci,
                        string.IsNullOrEmpty(moveStats.Status) ? "Terminal" : moveStats.Status,
                        elapsedMs, clockBeforeMs, false, false);
                    MatchAdjudicator.RecordFinish(outcome, terminalNow, pos, ply, null);
                    return outcome;
                }

                RecordMove(moveUci, "Illegal move", elapsedMs, clockBeforeMs,
                    moveStats.IsBookMove, false);
                string result = whiteToMove ? "0-1" : "1-0";
                MatchAdjudicator.RecordFinish(outcome, result, pos, ply, "illegal move");
                return outcome;
            }

            // Clock bookkeeping uses the real elapsed wall time. A move made
            // after the clock reached zero is a flag fall; the increment is
            // applied only after an in-time move and never rescues an overspend.
            bool flagged = false;
            int? clockAfterMs = clockBeforeMs;
            if (clock is not null)
            {
                flagged = clock.ApplyMove(whiteToMove, elapsedMs, out int remaining);
                clockAfterMs = remaining;
            }

            string status = flagged
                ? "Flagged"
                : moveStats.IsBookMove
                    ? "Book"
                    : (string.IsNullOrEmpty(moveStats.Status) ? "Completed" : moveStats.Status);
            RecordMove(moveUci, status, elapsedMs, clockAfterMs,
                moveStats.IsBookMove, flagged);

            if (flagged)
            {
                MatchAdjudicator.RecordFinish(outcome,
                    whiteToMove ? "0-1" : "1-0", pos, ply,
                    whiteToMove ? "white flagged" : "black flagged");
                return outcome;
            }

            outcome.Moves.Add(moveUci);
            pos.MakeMove(move);

            // Record repetition for the new position (before terminal check).
            MatchAdjudicator.RecordRepetition(repetition, pos);

            // Adjudication.
            string? terminal = MatchAdjudicator.CheckTerminal(pos, repetition);
            if (terminal is not null)
            {
                MatchAdjudicator.RecordFinish(outcome, terminal, pos, ply, null);
                return outcome;
            }
        }

        MatchAdjudicator.RecordFinish(outcome, "1/2-1/2", pos, moveCap * 2, "move cap");
        return outcome;
    }
}

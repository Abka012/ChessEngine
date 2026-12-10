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

    /// <summary>Print each game's FEN/PGN while the match runs.</summary>
    public bool PrintGames { get; set; } = true;

    /// <summary>Stop the match when the SPRT reaches a decision.</summary>
    public bool UseSprt { get; set; }

    /// <summary>Minimum games before SPRT can stop the match.</summary>
    public int MinGames { get; set; } = 10;

    public SprtSettings Sprt { get; set; } = new();

    /// <summary>
    /// Opening FENs to start games from. When null, the built-in balanced
    /// opening set is used. With color swapping, each opening is played once
    /// with each color.
    /// </summary>
    public IReadOnlyList<string>? Openings { get; set; }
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
        "rnbqkb1r/ppp2ppp/5n2/3pp3/2P5/2N3P1/PP1PPP1P/R1BQKBNR w KQkq - 0 4",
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
        // 1: Bishop's Opening — history not verified against FEN
        null,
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
        // 7: Alekhine — history not verified against FEN (sequence had illegal repeats)
        null,
        // 8: Nimzo-Indian — history not verified against FEN
        null,
        // 9: Two Knights — history not verified against FEN
        null,
        // 10: Pirc — history not verified against FEN
        null,
        // 11: Modern — history not verified against FEN
        null,
        // 12: French Tarrasch — history not verified against FEN
        null,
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

        var games = Enumerable.Range(0, config.Games).Select(i =>
        {
            string[] openings = config.Openings is { Count: > 0 }
                ? config.Openings.ToArray()
                : DefaultOpenings;
            int openingIndex = (config.SwapColors ? i / 2 : i) % openings.Length;
            string opening = openings[openingIndex];
            string[]? openingMoves = config.Openings is null
                ? DefaultOpeningMoves[openingIndex]?.ToArray()
                : null;
            return (index: i, engineAWhite: config.SwapColors ? (i % 2 == 0) : true,
                    opening, openingMoves);
        }).ToList();

        var lockObj = new object();
        int completed = 0;
        // Accumulators for search statistics across all games.
        // Book moves (IsBookMove) are excluded from depth/node/NPS/time averages
        // and counted separately.
        double engineADepthSum = 0, engineANodesSum = 0, engineATimeSum = 0, engineATTHitsSum = 0;
        double engineBDepthSum = 0, engineBNodesSum = 0, engineBTimeSum = 0, engineBTTHitsSum = 0;
        int engineAGames = 0, engineBGames = 0;
        int engineABookMoves = 0, engineBBookMoves = 0;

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
                        config.MoveCap, game.engineAWhite, game.opening, game.openingMoves);

                    lock (lockObj)
                    {
                        if (cts.IsCancellationRequested)
                            return;

                        result.TotalGames++;
                        int completedNow = ++completed;
                        Console.WriteLine($"  Game {completedNow}/{config.Games}: {outcome.ResultString} " +
                            $"({outcome.WhiteName} vs {outcome.BlackName})");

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

                            // Print per-game search statistics.
                            if (outcome.WhiteStats is { } ws)
                                Console.WriteLine($"  White stats: depth {ws.Depth} nodes {ws.Nodes} nps {ws.Nps} time {ws.TimeMs:F2}ms tbhits 0 book={ws.IsBookMove}");
                            if (outcome.BlackStats is { } bs)
                                Console.WriteLine($"  Black stats: depth {bs.Depth} nodes {bs.Nodes} nps {bs.Nps} time {bs.TimeMs:F2}ms tbhits 0 book={bs.IsBookMove}");
                        }

                        // Aggregate search statistics by engine (A or B).
                        if (game.engineAWhite)
                        {
                            result.EngineAName = outcome.WhiteName;
                            result.EngineBName = outcome.BlackName;
                            if (outcome.WhiteWin) result.EngineAWins++;
                            else if (outcome.Draw) result.Draws++;
                            else result.EngineBWins++;

                            if (outcome.WhiteStats is { } ws)
                            {
                                if (ws.IsBookMove)
                                    engineABookMoves++;
                                else
                                {
                                    engineADepthSum += ws.Depth;
                                    engineANodesSum += ws.Nodes;
                                    engineATimeSum += ws.TimeMs;
                                    engineATTHitsSum += ws.TThits;
                                    engineAGames++;
                                }
                            }
                            if (outcome.BlackStats is { } bs)
                            {
                                if (bs.IsBookMove)
                                    engineBBookMoves++;
                                else
                                {
                                    engineBDepthSum += bs.Depth;
                                    engineBNodesSum += bs.Nodes;
                                    engineBTimeSum += bs.TimeMs;
                                    engineBTTHitsSum += bs.TThits;
                                    engineBGames++;
                                }
                            }
                        }
                        else
                        {
                            result.EngineAName = outcome.BlackName;
                            result.EngineBName = outcome.WhiteName;
                            if (outcome.BlackWin) result.EngineAWins++;
                            else if (outcome.Draw) result.Draws++;
                            else result.EngineBWins++;

                            if (outcome.BlackStats is { } bs)
                            {
                                if (bs.IsBookMove)
                                    engineABookMoves++;
                                else
                                {
                                    engineADepthSum += bs.Depth;
                                    engineANodesSum += bs.Nodes;
                                    engineATimeSum += bs.TimeMs;
                                    engineATTHitsSum += bs.TThits;
                                    engineAGames++;
                                }
                            }
                            if (outcome.WhiteStats is { } ws)
                            {
                                if (ws.IsBookMove)
                                    engineBBookMoves++;
                                else
                                {
                                    engineBDepthSum += ws.Depth;
                                    engineBNodesSum += ws.Nodes;
                                    engineBTimeSum += ws.TimeMs;
                                    engineBTTHitsSum += ws.TThits;
                                    engineBGames++;
                                }
                            }
                        }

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

        // Compute average statistics.
        if (engineAGames > 0)
        {
            result.EngineAAvgDepth = engineADepthSum / engineAGames;
            result.EngineAAvgNodes = engineANodesSum / engineAGames;
            // NPS = total nodes / total time (not average of per-game NPS).
            result.EngineAAvgNps = engineATimeSum > 0
                ? engineANodesSum / (engineATimeSum / 1000.0)
                : 0;
            result.EngineAAvgTimeMs = engineATimeSum / engineAGames;
            result.EngineAAvgTTHits = engineATTHitsSum / engineAGames;
        }
        if (engineBGames > 0)
        {
            result.EngineBAvgDepth = engineBDepthSum / engineBGames;
            result.EngineBAvgNodes = engineBNodesSum / engineBGames;
            result.EngineBAvgNps = engineBTimeSum > 0
                ? engineBNodesSum / (engineBTimeSum / 1000.0)
                : 0;
            result.EngineBAvgTimeMs = engineBTimeSum / engineBGames;
            result.EngineBAvgTTHits = engineBTTHitsSum / engineBGames;
        }

        return result;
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

    private static MatchGameOutcome PlayGame(
        string enginePath, string engineArgs, int ourHashMB,
        string opponentPath, string? opponentArgs, int opponentHashMB,
        MatchMode mode, int depth, int moveTimeMs,
        int clockBaseMs, int clockIncrementMs,
        int moveCap, bool engineAWhite, string startFen, string[]? openingMoves)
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

        engineA.Uci();
        engineA.IsReadySync();
        engineA.SetOption("Hash", ourHashMB.ToString());
        engineA.SetOption("Threads", "1");
        engineA.SetOption("Move Overhead", "50");

        engineB.Uci();
        engineB.IsReadySync();
        engineB.SetOption("Hash", opponentHashMB.ToString());

        outcome.WhiteName = engineAWhite
            ? (engineA.EngineName.Length > 0 ? engineA.EngineName : "My Engine")
            : (engineB.EngineName.Length > 0 ? engineB.EngineName : "Stockfish");
        outcome.BlackName = engineAWhite
            ? (engineB.EngineName.Length > 0 ? engineB.EngineName : "Stockfish")
            : (engineA.EngineName.Length > 0 ? engineA.EngineName : "My Engine");

        Position pos = Fen.Parse(startFen);
        int whiteClockMs = clockBaseMs;
        int blackClockMs = clockBaseMs;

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

            int myClock = whiteToMove ? whiteClockMs : blackClockMs;
            int opponentClock = whiteToMove ? blackClockMs : whiteClockMs;

            DateTime t0 = DateTime.Now;
            string bestmoveLine;
            try
            {
                var whiteStats = new UciEngine.SearchStats();
                var blackStats = new UciEngine.SearchStats();
                bestmoveLine = engine.Go(Fen.Write(pos),
                    depth: mode == MatchMode.FixedDepth ? depth : null,
                    movetime: mode == MatchMode.MoveTime ? moveTimeMs : null,
                    wtime: mode == MatchMode.Clock ? myClock : null,
                    btime: mode == MatchMode.Clock ? opponentClock : null,
                    winc: mode == MatchMode.Clock ? clockIncrementMs : null,
                    binc: mode == MatchMode.Clock ? clockIncrementMs : null,
                    stats: whiteToMove ? whiteStats : blackStats);

                // Record statistics for the engine that just moved.
                if (whiteToMove)
                    outcome.WhiteStats = whiteStats;
                else
                    outcome.BlackStats = blackStats;
            }
            catch (Exception ex)
            {
                // Engine failed to respond (timeout/crash) — opponent wins.
                string result = whiteToMove ? "0-1" : "1-0";
                MatchAdjudicator.RecordFinish(outcome, result, pos, ply, $"engine error: {ex.Message}");
                return outcome;
            }

            int elapsedMs = (int)(DateTime.Now - t0).TotalMilliseconds;

            string[] parts = bestmoveLine.Split(' ');
            string moveUci = parts[0];

            Move move;
            if (!Move.TryFromUci(moveUci, pos, out move))
            {
                string result = whiteToMove ? "0-1" : "1-0";
                MatchAdjudicator.RecordFinish(outcome, result, pos, ply, "illegal move");
                return outcome;
            }

            outcome.Moves.Add(moveUci);
            pos.MakeMove(move);

            // Record repetition for the new position (before terminal check).
            MatchAdjudicator.RecordRepetition(repetition, pos);

            // Clock bookkeeping (actual elapsed time).
            if (mode == MatchMode.Clock)
            {
                if (whiteToMove)
                {
                    whiteClockMs = Math.Max(0, whiteClockMs - elapsedMs + clockIncrementMs);
                    if (whiteClockMs <= 0 && clockIncrementMs == 0)
                    {
                        MatchAdjudicator.RecordFinish(outcome, "0-1", pos, ply, "white flagged");
                        return outcome;
                    }
                }
                else
                {
                    blackClockMs = Math.Max(0, blackClockMs - elapsedMs + clockIncrementMs);
                    if (blackClockMs <= 0 && clockIncrementMs == 0)
                    {
                        MatchAdjudicator.RecordFinish(outcome, "1-0", pos, ply, "black flagged");
                        return outcome;
                    }
                }
            }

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

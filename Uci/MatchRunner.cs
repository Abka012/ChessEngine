using System.Numerics;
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
    public int OurHashMB { get; set; } = 16;
    public int StockfishHashMB { get; set; } = 16;
}

public static class MatchRunner
{
    /// <summary>
/// Plays a match between our engine and Stockfish using the UCI protocol.
/// Both engines are launched as subprocesses. Supports concurrent games,
/// color swapping, adjudication, and Elo estimation.
/// </summary>
/// <param name="config">Match configuration.</param>
/// <returns>Match result with wins, draws, score, and Elo estimate.</returns>
public static MatchResult Run(MatchConfig config)
    {
        string stockfishPath = ResolveStockfish();
        string enginePath = ResolveEnginePath(config.EnginePath);

        var result = new MatchResult
        {
            EngineAName = "My Engine",
            EngineBName = "Stockfish",
        };

        var games = Enumerable.Range(0, config.Games).Select(i =>
            (index: i, engineAWhite: config.SwapColors ? (i % 2 == 0) : true)).ToList();

        var lockObj = new object();
        int completed = 0;

        Parallel.ForEach(games, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, config.Concurrency) }, game =>
        {
            var outcome = PlayGame(
                enginePath, config.EngineArgs, config.OurHashMB,
                stockfishPath, config.StockfishHashMB,
                config.Mode, config.Depth, config.MoveTimeMs,
                config.ClockBaseMs, config.ClockIncrementMs,
                config.MoveCap, game.engineAWhite);

            lock (lockObj)
            {
                result.TotalGames++;
                int completedNow = ++completed;
                Console.WriteLine($"  Game {completedNow}/{config.Games}: {outcome.ResultString} " +
                    $"({outcome.WhiteName} vs {outcome.BlackName})");

                Console.WriteLine($"  FEN: {outcome.FinalFen}");

                try
                {
                    Console.WriteLine(PgnWriter.WriteGame(
                        outcome.WhiteName,
                        outcome.BlackName,
                        outcome.Result,
                        outcome.Moves));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  PGN generation failed: {ex.Message}");
                }

                if (!string.IsNullOrEmpty(outcome.Reason))
                    Console.WriteLine($"  Reason: {outcome.Reason}");

                if (game.engineAWhite)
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
            }
        });

        return result;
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

    private sealed class GameOutcome
    {
        public string WhiteName = "";
        public string BlackName = "";
        public bool WhiteWin;
        public bool BlackWin;
        public bool Draw;
        public string ResultString = "";
        public string Result = "";
        public string FinalFen = "";
        public string Reason = "";
        public List<string> Moves = new();
    }

    private static GameOutcome PlayGame(
        string enginePath, string engineArgs, int ourHashMB,
        string stockfishPath, int stockfishHashMB,
        MatchMode mode, int depth, int moveTimeMs,
        int clockBaseMs, int clockIncrementMs,
        int moveCap, bool engineAWhite)
    {
        var outcome = new GameOutcome
        {
            WhiteName = engineAWhite ? "My Engine" : "Stockfish",
            BlackName = engineAWhite ? "Stockfish" : "My Engine",
        };

        using var engineA = new UciEngine(enginePath, engineArgs);
        using var engineB = new UciEngine(stockfishPath, null);

        engineA.Uci();
        engineA.IsReadySync();
        engineA.SetOption("Hash", ourHashMB.ToString());
        engineA.SetOption("Threads", "1");
        engineA.SetOption("Move Overhead", "50");

        engineB.Uci();
        engineB.IsReadySync();
        engineB.SetOption("Hash", stockfishHashMB.ToString());

        outcome.WhiteName = engineAWhite
            ? (engineA.EngineName.Length > 0 ? engineA.EngineName : "My Engine")
            : (engineB.EngineName.Length > 0 ? engineB.EngineName : "Stockfish");
        outcome.BlackName = engineAWhite
            ? (engineB.EngineName.Length > 0 ? engineB.EngineName : "Stockfish")
            : (engineA.EngineName.Length > 0 ? engineA.EngineName : "My Engine");

        Position pos = Fen.Parse(Fen.Initial);
        int whiteClockMs = clockBaseMs;
        int blackClockMs = clockBaseMs;

        // Honor color swap: pick which engine actually plays White / Black.
        UciEngine whiteEngine = engineAWhite ? engineA : engineB;
        UciEngine blackEngine = engineAWhite ? engineB : engineA;

        var repetition = new Dictionary<ulong, int>();
        RecordRepetition(repetition, pos);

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
                bestmoveLine = engine.Go(Fen.Write(pos),
                    depth: mode == MatchMode.FixedDepth ? depth : null,
                    movetime: mode == MatchMode.MoveTime ? moveTimeMs : null,
                    wtime: mode == MatchMode.Clock ? myClock : null,
                    btime: mode == MatchMode.Clock ? opponentClock : null,
                    winc: mode == MatchMode.Clock ? clockIncrementMs : null,
                    binc: mode == MatchMode.Clock ? clockIncrementMs : null);
            }
            catch (Exception ex)
            {
                // Engine failed to respond (timeout/crash) — opponent wins.
                string result = whiteToMove ? "0-1" : "1-0";
                RecordFinish(outcome, result, pos, ply, $"engine error: {ex.Message}");
                return outcome;
            }

            int elapsedMs = (int)(DateTime.Now - t0).TotalMilliseconds;

            string[] parts = bestmoveLine.Split(' ');
            string moveUci = parts[0];

            Move move;
            if (!Move.TryFromUci(moveUci, pos, out move))
            {
                string result = whiteToMove ? "0-1" : "1-0";
                RecordFinish(outcome, result, pos, ply, "illegal move");
                return outcome;
            }

            outcome.Moves.Add(moveUci);
            pos.MakeMove(move);

            // Record repetition for the new position (before terminal check).
            RecordRepetition(repetition, pos);

            // Clock bookkeeping (actual elapsed time).
            if (mode == MatchMode.Clock)
            {
                if (whiteToMove)
                {
                    whiteClockMs = Math.Max(0, whiteClockMs - elapsedMs + clockIncrementMs);
                    if (whiteClockMs <= 0 && clockIncrementMs == 0)
                    {
                        RecordFinish(outcome, "0-1", pos, ply, "white flagged");
                        return outcome;
                    }
                }
                else
                {
                    blackClockMs = Math.Max(0, blackClockMs - elapsedMs + clockIncrementMs);
                    if (blackClockMs <= 0 && clockIncrementMs == 0)
                    {
                        RecordFinish(outcome, "1-0", pos, ply, "black flagged");
                        return outcome;
                    }
                }
            }

            // Adjudication.
            string? terminal = CheckTerminal(pos, repetition);
            if (terminal is not null)
            {
                RecordFinish(outcome, terminal, pos, ply, null);
                return outcome;
            }
        }

        RecordFinish(outcome, "1/2-1/2", pos, moveCap * 2, "move cap");
        return outcome;
    }

    private static string? CheckTerminal(Position pos, Dictionary<ulong, int> repetition)
    {
        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);

        if (n == 0)
        {
            bool inCheck = Legality.IsInCheck(pos);
            return inCheck ? (pos.WhiteToMove ? "0-1" : "1-0") : "1/2-1/2";
        }

        if (pos.HalfmoveClock >= 100) return "1/2-1/2";

        if (IsInsufficientMaterial(pos)) return "1/2-1/2";

        ulong key = PolyglotHash.Compute(pos);
        if (repetition.TryGetValue(key, out int count) && count >= 3) return "1/2-1/2";

        return null;
    }

    private static void RecordRepetition(Dictionary<ulong, int> repetition, Position pos)
    {
        ulong key = PolyglotHash.Compute(pos);
        repetition[key] = repetition.TryGetValue(key, out int c) ? c + 1 : 1;
    }

    private static bool IsInsufficientMaterial(Position pos)
    {
        int count = 0;
        bool whiteBishop = false, whiteKnight = false;
        bool blackBishop = false, blackKnight = false;

        for (int p = 0; p < 12; p++)
        {
            count += BitOperations.PopCount(pos.Pieces[p]);
            switch ((Piece)p)
            {
                case Piece.WhiteBishop: whiteBishop = true; break;
                case Piece.WhiteKnight: whiteKnight = true; break;
                case Piece.BlackBishop: blackBishop = true; break;
                case Piece.BlackKnight: blackKnight = true; break;
            }
        }

        if (count == 2) return true;
        if (count == 3 && (whiteBishop ^ whiteKnight) && !blackBishop && !blackKnight) return true;
        if (count == 3 && (blackBishop ^ blackKnight) && !whiteBishop && !whiteKnight) return true;
        return false;
    }

    private static void RecordFinish(GameOutcome outcome, string result, Position pos, int ply, string? reason)
    {
        outcome.ResultString = result + (reason is not null ? $" ({reason})" : "");
        outcome.Result = result;
        outcome.FinalFen = Fen.Write(pos);
        outcome.Reason = reason ?? "";
        switch (result)
        {
            case "1-0": outcome.WhiteWin = true; break;
            case "0-1": outcome.BlackWin = true; break;
            default: outcome.Draw = true; break;
        }
    }
}

using System.Diagnostics;

/// <summary>
/// Non-interactive command-line entry points used for benchmarking and
/// automated matches. The interactive menu remains the default.
/// </summary>
public static class CommandLine
{
    /// <summary>
    /// Run a non-interactive command when the arguments match one. Returns true
    /// when a command was handled (and the process should exit).
    /// </summary>
    public static bool TryRun(string[] args)
    {
        if (Has(args, "--uci"))
        {
            UciLoop.Run();
            return true;
        }

        if (Has(args, "--bench"))
        {
            RunBench(args);
            return true;
        }

        if (Has(args, "--match"))
        {
            RunMatch(args);
            return true;
        }

        return false;
    }

    private static void RunBench(string[] args)
    {
        int depth = GetInt(args, "--depth", 8);
        string[] positions =
        {
            Fen.Initial,
            Fen.Kiwipete,
            "r4rk1/1pp1qppp/p1np1n2/2b1p1B1/2B1P1b1/P1NP1N2/1PP1QPPP/R4RK1 w - - 0 10",
            "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1",
        };

        long totalNodes = 0;
        var total = Stopwatch.StartNew();

        foreach (string fen in positions)
        {
            Position pos = Fen.Parse(fen);
            var result = Search.Think(pos, SearchLimits.Depth(depth));

            totalNodes += result.Nodes;
            double nps = result.Elapsed.TotalSeconds > 0
                ? result.Nodes / result.Elapsed.TotalSeconds
                : 0;

            Console.WriteLine(
                $"{result.Score,7}  depth {result.Depth,2}  nodes {result.Nodes,10}  " +
                $"time {result.Elapsed.TotalMilliseconds,7:F0} ms  nps {nps,10:F0}  " +
                $"pv {result.PrincipalVariation}");
        }

        total.Stop();
        double totalNps = total.Elapsed.TotalSeconds > 0
            ? totalNodes / total.Elapsed.TotalSeconds
            : 0;
        Console.WriteLine($"total: {totalNodes} nodes in {total.Elapsed.TotalMilliseconds:F0} ms " +
                          $"({totalNps:F0} nps)");
    }

    private static void RunMatch(string[] args)
    {
        var config = new MatchConfig
        {
            Mode = MatchMode.MoveTime,
            MoveTimeMs = GetInt(args, "--movetime", 100),
            Games = GetInt(args, "--games", 2),
            Concurrency = GetInt(args, "--concurrency", 1),
            MoveCap = GetInt(args, "--move-cap", 250),
            PrintGames = !Has(args, "--no-pgn"),
            PrintMoveStats = Has(args, "--move-stats"),
        };

        int clockBaseMs = GetInt(args, "--clock-base-ms", 0);
        if (clockBaseMs > 0)
        {
            config.Mode = MatchMode.Clock;
            config.ClockBaseMs = clockBaseMs;
            config.ClockIncrementMs = GetInt(args, "--clock-inc-ms", 0);
        }

        config.MoveOverheadMs = GetInt(args, "--move-overhead", config.MoveOverheadMs);
        config.TimeManagement.HorizonMoves =
            GetInt(args, "--time-horizon", config.TimeManagement.HorizonMoves);
        int timeFraction = GetInt(args, "--time-fraction", -1);
        if (timeFraction > 0)
            config.TimeManagement.MaxTimeFraction = timeFraction / 100.0;
        int hardMultiplier = GetInt(args, "--hard-multiplier", -1);
        if (hardMultiplier > 0)
            config.TimeManagement.HardMultiplier = hardMultiplier / 100.0;
        int incrementFraction = GetInt(args, "--increment-fraction", -1);
        if (incrementFraction >= 0)
            config.TimeManagement.IncrementFraction = incrementFraction / 100.0;
        config.TimeManagement.MinThinkMs =
            GetInt(args, "--min-think-ms", config.TimeManagement.MinThinkMs);

        string? engine = GetString(args, "--engine");
        if (engine is not null)
            config.EnginePath = engine;

        string? engineArgs = GetString(args, "--engine-args");
        if (engineArgs is not null)
            config.EngineArgs = engineArgs;

        string? opponent = GetString(args, "--opponent");
        if (opponent is not null)
        {
            config.OpponentPath = opponent;
            config.OpponentArgs = GetString(args, "--opponent-args") ?? "--uci";
        }

        string? openingFile = GetString(args, "--opening-file");
        if (openingFile is not null)
        {
            config.Openings = File.ReadAllLines(openingFile)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#'))
                .ToArray();
        }

        string? openingMode = GetString(args, "--opening-mode");
        if (openingMode is not null)
        {
            config.OpeningMode = openingMode.ToLowerInvariant() switch
            {
                "variety" => OpeningScheduleMode.Variety,
                "paired" => OpeningScheduleMode.Paired,
                _ => throw new ArgumentException(
                    $"Unknown opening mode '{openingMode}'. Use 'variety' or 'paired'."),
            };
        }

        int openingSeed = GetInt(args, "--opening-seed", -1);
        if (openingSeed >= 0)
            config.OpeningSeed = openingSeed;

        config.UseOpeningBook = !Has(args, "--no-book");

        int bookSeed = GetInt(args, "--book-seed", -1);
        if (bookSeed >= 0)
            config.BookSeed = bookSeed;

        int bookMaxPly = GetInt(args, "--book-max-ply", -1);
        if (bookMaxPly >= 0)
            config.BookMaxPly = bookMaxPly;

        double bookVariety = GetDouble(args, "--book-variety", -1);
        if (bookVariety >= 0)
            config.BookVariety = bookVariety / 10.0;

        if (GetInt(args, "--depth", 0) is int depth && depth > 0)
        {
            config.Mode = MatchMode.FixedDepth;
            config.Depth = depth;
        }

        double sprtElo1 = GetDouble(args, "--sprt", 0);
        if (sprtElo1 > 0)
        {
            config.UseSprt = true;
            config.MinGames = GetInt(args, "--min-games", 10);
            config.Sprt.Elo1 = sprtElo1;
            config.PrintGames = false;
        }

        MatchResult result = MatchRunner.Run(config);

        Console.WriteLine("\n=== Match Results ===");
        Console.WriteLine($"{result.EngineAName} vs {result.EngineBName}");
        Console.WriteLine($"Games: {result.TotalGames}");
        Console.WriteLine($"{result.EngineAName} wins: {result.EngineAWins}");
        Console.WriteLine($"{result.EngineBName} wins: {result.EngineBWins}");
        Console.WriteLine($"Draws: {result.Draws}");
        Console.WriteLine($"Score: {result.EngineAScore:F2}/{result.TotalGames} " +
                          $"({result.EngineAPercent:F1}%)");
        if (!result.EloIsReliable)
            Console.WriteLine($"Elo: n/a (need {MatchResult.MinGamesForElo} games for a reliable estimate, " +
                              $"have {result.TotalGames})");
        else if (!result.EloIsDefined)
            Console.WriteLine($"Elo: n/a (score {result.EngineAScore:F1}/{result.TotalGames} " +
                              "has no finite rating difference)");
        else
            Console.WriteLine($"Elo: {result.EloEstimate:+0.0;-0.0}");

        if (result.TotalGames > 0)
            MatchReport.PrintMatchStatistics(result);

        if (result.Sprt is { } sprt)
        {
            Console.WriteLine(
                $"SPRT: LLR {sprt.Llr:F2} (bounds {sprt.LowerBound:F2}..{sprt.UpperBound:F2}) " +
                (sprt.Finished
                    ? (sprt.AcceptAlternative ? "accept H1" : "accept H0")
                    : "inconclusive"));
        }
    }

    private static bool Has(string[] args, string name) =>
        args.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static string? GetString(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }
        return null;
    }

    private static int GetInt(string[] args, string name, int fallback) =>
        int.TryParse(GetString(args, name), out int value) ? value : fallback;

    private static double GetDouble(string[] args, string name, double fallback) =>
        double.TryParse(GetString(args, name), out double value) ? value : fallback;
}

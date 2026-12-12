/// <summary>
/// Interactive menu for configuring and running a match against Stockfish.
/// Prompts for time control, number of games, color swapping, and concurrency.
/// </summary>
internal static class MatchMenu
{
    /// <summary>
    /// Run the interactive match configuration menu and start the match.
    /// </summary>
    public static void Run()
    {
        Console.WriteLine("\n=== Engine vs Stockfish Match ===");

        Console.WriteLine("Match format:");
        Console.WriteLine("  1. Fixed depth (e.g. 5, 10, 15)");
        Console.WriteLine("  2. Fixed move time (e.g. 100ms, 500ms, 1s, 5s)");
        Console.WriteLine("  3. Clock-based (e.g. 1+0, 3+2, 5+0, 10+5)");
        Console.Write("Choose format: ");
        string? modeInput = Console.ReadLine();
        MatchMode mode = modeInput switch
        {
            "2" => MatchMode.MoveTime,
            "3" => MatchMode.Clock,
            _ => MatchMode.FixedDepth,
        };

        var config = new MatchConfig { Mode = mode };

        switch (mode)
        {
            case MatchMode.FixedDepth:
                config.Depth = PromptInt("Engine search depth (default 5): ", 5);
                break;
            case MatchMode.MoveTime:
                config.MoveTimeMs = PromptInt("Move time in ms (default 1000): ", 1000);
                break;
            case MatchMode.Clock:
                int baseMin = PromptInt("Clock base minutes (default 5): ", 5);
                int incSec = PromptInt("Clock increment seconds (default 0): ", 0);
                config.ClockBaseMs = baseMin * 60_000;
                config.ClockIncrementMs = incSec * 1000;
                break;
        }

        Console.Write("Opponent engine path (blank = Stockfish): ");
        string? opponent = Console.ReadLine();
        if (!string.IsNullOrWhiteSpace(opponent))
        {
            config.OpponentPath = opponent.Trim();
            config.OpponentArgs = "--uci";
        }

        config.Games = PromptInt("Number of games (default 2): ", 2);
        Console.Write("Swap colors each game? (y/n, default y): ");
        string? swap = Console.ReadLine();
        config.SwapColors = string.IsNullOrWhiteSpace(swap) || swap.StartsWith("y", StringComparison.OrdinalIgnoreCase);
        config.Concurrency = PromptInt("Concurrent games (default 1): ", 1);

        Console.Write("Use SPRT early stopping? (y/n, default n): ");
        string? sprt = Console.ReadLine();
        if (sprt?.StartsWith("y", StringComparison.OrdinalIgnoreCase) == true)
        {
            config.UseSprt = true;
            config.PrintGames = false;
            config.MinGames = PromptInt("Minimum games before stopping (default 10): ", 10);
            config.Sprt.Elo0 = 0;
            config.Sprt.Elo1 = PromptDouble("Alternative hypothesis Elo (default 5): ", 5);
        }

        Console.WriteLine("\nStarting match...");
        MatchResult result = MatchRunner.Run(config);

        Console.WriteLine("\n=== Match Results ===");
        Console.WriteLine($"{result.EngineAName} vs {result.EngineBName}");
        Console.WriteLine($"Games:     {result.TotalGames}");
        Console.WriteLine($"{result.EngineAName} wins:   {result.EngineAWins}");
        Console.WriteLine($"{result.EngineBName} wins:   {result.EngineBWins}");
        Console.WriteLine($"Draws:         {result.Draws}");
        Console.WriteLine($"Score:         {result.EngineAScore:F2} / {result.TotalGames} ({result.EngineAPercent:F1}%)");
        if (!result.EloIsReliable)
        {
            Console.WriteLine($"Elo estimate:  n/a (need {MatchResult.MinGamesForElo} games for a reliable estimate, " +
                              $"have {result.TotalGames})");
        }
        else if (!result.EloIsDefined)
        {
            Console.WriteLine($"Elo estimate:  n/a (score {result.EngineAScore:F1}/{result.TotalGames} " +
                              "has no finite rating difference)");
        }
        else
        {
            Console.WriteLine($"Elo estimate:  {result.EloEstimate:+0.0;-0.0} +/- {result.EloConfidenceInterval:F0}");
        }

        if (result.TotalGames > 0)
            MatchReport.PrintMatchStatistics(result);

        if (result.Sprt is { } sprtResult)
        {
            Console.WriteLine(
                $"SPRT:          LLR {sprtResult.Llr:F2} " +
                $"(bounds {sprtResult.LowerBound:F2}..{sprtResult.UpperBound:F2}) " +
                (sprtResult.Finished
                    ? (sprtResult.AcceptAlternative ? "accept H1" : "accept H0")
                    : "inconclusive"));
        }
    }

    private static int PromptInt(string prompt, int defaultValue)
    {
        Console.Write(prompt);
        string? input = Console.ReadLine();
        if (int.TryParse(input, out int value) && value > 0)
            return value;
        return defaultValue;
    }

    private static double PromptDouble(string prompt, double defaultValue)
    {
        Console.Write(prompt);
        string? input = Console.ReadLine();
        if (double.TryParse(input, out double value))
            return value;
        return defaultValue;
    }
}

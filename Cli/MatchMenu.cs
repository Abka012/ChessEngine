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
                Console.Write("Engine search depth (default 5): ");
                config.Depth = PromptInt("Engine search depth (default 5): ", 5);
                break;
            case MatchMode.MoveTime:
                Console.Write("Move time in ms (default 1000): ");
                config.MoveTimeMs = PromptInt("Move time in ms (default 1000): ", 1000);
                break;
            case MatchMode.Clock:
                Console.Write("Clock base minutes (default 5): ");
                int baseMin = PromptInt("Clock base minutes (default 5): ", 5);
                Console.Write("Clock increment seconds (default 0): ");
                int incSec = PromptInt("Clock increment seconds (default 0): ", 0);
                config.ClockBaseMs = baseMin * 60_000;
                config.ClockIncrementMs = incSec * 1000;
                break;
        }

        config.Games = PromptInt("Number of games (default 2): ", 2);
        Console.Write("Swap colors each game? (y/n, default y): ");
        string? swap = Console.ReadLine();
        config.SwapColors = string.IsNullOrWhiteSpace(swap) || swap.StartsWith("y", StringComparison.OrdinalIgnoreCase);
        config.Concurrency = PromptInt("Concurrent games (default 1): ", 1);

        Console.WriteLine("\nStarting match...");
        MatchResult result = MatchRunner.Run(config);

        Console.WriteLine("\n=== Match Results ===");
        Console.WriteLine($"{result.EngineAName} vs {result.EngineBName}");
        Console.WriteLine($"Games:     {result.TotalGames}");
        Console.WriteLine($"{result.EngineAName} wins:   {result.EngineAWins}");
        Console.WriteLine($"{result.EngineBName} wins:   {result.EngineBWins}");
        Console.WriteLine($"Draws:         {result.Draws}");
        Console.WriteLine($"Score:         {result.EngineAScore:F2} / {result.TotalGames} ({result.EngineAPercent:F1}%)");
        if (!double.IsNaN(result.EloConfidenceInterval))
        {
            Console.WriteLine($"Elo estimate:  {result.EloEstimate:+0.0;-0.0} +/- {result.EloConfidenceInterval:F0}");
        }
        else
        {
            Console.WriteLine($"Elo estimate:  {result.EloEstimate:+0.0;-0.0} (too few games for CI)");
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
}

internal class Program
{
    static void Main(string[] args)
    {
        // Initialize magic bitboards once up front so the (one-time) cost is not
        // paid inside a timed search.
        Magic.Init();

        // When launched with --uci the engine speaks the UCI protocol on stdin/stdout
        // (used by the match framework and by external GUIs).
        if (args.Length > 0 && args.Contains("--uci", StringComparer.OrdinalIgnoreCase))
        {
            UciLoop.Run();
            return;
        }

        while (true)
        {
            Console.WriteLine("=== Chess Engine ===");
            Console.WriteLine("1. Match vs Stockfish (configurable)");
            Console.WriteLine("2. Play against your engine");
            Console.WriteLine("3. Run as UCI engine");
            Console.WriteLine("4. Exit");
            Console.Write("Choose an option: ");

            string? choice = Console.ReadLine();
            if (choice == null) return;

            switch (choice)
            {
                case "1":
                    MatchMenu.Run();
                    break;
                case "2":
                    HumanGame.RunHumanVsEngine();
                    break;
                case "3":
                    UciLoop.Run();
                    break;
                case "4":
                    Console.WriteLine("Goodbye.");
                    return;
                default:
                    Console.WriteLine("Invalid option.");
                    break;
            }
        }
    }
}

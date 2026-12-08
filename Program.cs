internal class Program
{
    static void Main()
    {
        Console.WriteLine("=== Chess Engine ===");
        Console.WriteLine("1. Watch engine vs Stockfish (live)");
        Console.WriteLine("2. Play against your engine");
        Console.WriteLine("3. Exit");
        Console.Write("Choose an option: ");

        string? choice = Console.ReadLine();

        switch (choice)
        {
            case "1":
                EngineMatch.RunEngineVsStockfish();
                break;
            case "2":
                HumanGame.RunHumanVsEngine();
                break;
            default:
                Console.WriteLine("Goodbye.");
                break;
        }
    }
}

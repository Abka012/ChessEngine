internal class Program
{
    static void Main()
    {
        Position position = Fen.Parse("4k3/8/8/8/8/8/4P3/4K3 w - - 0 1");

        Console.WriteLine(PositionPrinter.Render(position));

        for (int depth = 1; depth <= 4; depth++)
        {
            int score = AlphaBetaSearch.Search(position, depth);
            Console.WriteLine($"Depth {depth}: score {score}");

            position.Validate();
        }
    }
}

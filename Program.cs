internal class Program
{
    static void Main()
    {
        var pos = Fen.Parse(Fen.Initial);
        for (int d = 1; d <= 5; d++)
            System.Console.WriteLine($"perft({d}) = {Perft.Run(pos, d)}");

        System.Console.WriteLine();

        var kp = Fen.Parse(Fen.Kiwipete);
        for (int d = 1; d <= 4; d++)
            System.Console.WriteLine($"kiwipete perft({d}) = {Perft.Run(kp, d)}");
    }
}
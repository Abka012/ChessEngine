internal class Program
{
    static void Main()
    {
        Magic.Init();

        var pos = Fen.Parse(Fen.Initial);
        for (int d = 1; d <= 6; d++)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            ulong nodes = Perft.Run(pos, d);
            sw.Stop();
            System.Console.WriteLine($"perft({d}) = {nodes,12}   {sw.Elapsed.TotalSeconds,7:F2}s");
        }

        System.Console.WriteLine();

        var kp = Fen.Parse(Fen.Kiwipete);
        for (int d = 1; d <= 5; d++)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            ulong nodes = Perft.Run(kp, d);
            sw.Stop();
            System.Console.WriteLine($"kiwipete({d}) = {nodes,12}   {sw.Elapsed.TotalSeconds,7:F2}s");
        }
    }
}
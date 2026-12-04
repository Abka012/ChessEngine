internal class Program
{
    static void Main()
    {
        Magic.Init();   // call once at startup

        var pos = Fen.Parse(Fen.Initial);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        ulong nodes = Perft.Run(pos, 5);
        sw.Stop();
        System.Console.WriteLine(
            $"perft(5) = {nodes} in {sw.Elapsed.TotalSeconds:F2}s "
          + $"({nodes / sw.Elapsed.TotalSeconds / 1_000_000:F2} Mnps)");
    }
}
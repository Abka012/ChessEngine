internal class Program
{
    const string InitialFen  = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
    const string KiwipeteFen = "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq -";

    static void Main()
    {
        System.Console.WriteLine("Initial position:");
        System.Console.WriteLine(FenBoard.Render(InitialFen));
        System.Console.WriteLine();
        System.Console.WriteLine("Kiwipete:");
        System.Console.WriteLine(FenBoard.Render(KiwipeteFen));
        System.Console.WriteLine();

        ulong nodes = Perft.Run(new Position(), 0);
        System.Console.WriteLine($"perft(0) = {nodes}");  // 1
    }
}
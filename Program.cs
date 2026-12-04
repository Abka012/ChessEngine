internal class Program
{
    static void Main()
    {
        Span<Move> buf = stackalloc Move[256];

        var initial = Fen.Parse(Fen.Initial);
        int n1 = MoveGenerator.GeneratePseudoLegal(initial, buf);
        System.Console.WriteLine($"Initial position: {n1} pseudo-legal moves");

        var kiwipete = Fen.Parse(Fen.Kiwipete);
        int n2 = MoveGenerator.GeneratePseudoLegal(kiwipete, buf);
        System.Console.WriteLine($"Kiwipete:         {n2} pseudo-legal moves");

        for (int i = 0; i < n1; i++) System.Console.Write(buf[i].ToUci() + " ");
        System.Console.WriteLine();
    }
}
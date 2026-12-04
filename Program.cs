internal class Program
{
    static void Main()
    {
        var pos = Fen.Parse(Fen.Kiwipete);
        System.Console.WriteLine(PositionPrinter.Render(pos));

        string roundTripped = Fen.Write(pos);
        System.Console.WriteLine("Round-trip: " + roundTripped);
    }
}
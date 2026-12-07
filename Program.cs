internal class Program
{
    static void Main()
    {
        TestQuiescence(
            "q3k3/8/8/8/8/8/8/R3K3 w - - 0 1",
            expected: 500,
            name: "capture hanging queen");

        TestQuiescence(
            "4k3/3p4/8/8/8/8/8/3QK3 w - - 0 1",
            expected: 800,
            name: "do not take poisoned pawn");

        TestQuiescence(
            "k7/4P3/8/8/8/8/8/4K3 w - - 0 1",
            expected: 900,
            name: "promotion");

        TestQuiescence(
            "4k3/8/8/8/8/8/4P3/4K3 b - - 0 1",
            expected: -100,
            name: "black side-to-move sign");
    }

    static void TestQuiescence(string fen, int expected, string name)
    {
        Position pos = Fen.Parse(fen);
        string before = Fen.Write(pos);

        // depth 0 -> Negamax immediately calls Quiescence
        int score = AlphaBetaSearch.Search(pos, 0);

        pos.Validate();
        bool restored = Fen.Write(pos) == before;
        bool passed = score == expected && restored;

        Console.WriteLine($"{name}");
        Console.WriteLine($"  FEN:      {fen}");
        Console.WriteLine($"  score:    {score}");
        Console.WriteLine($"  expected: {expected}");
        Console.WriteLine($"  restored: {restored}");
        Console.WriteLine($"  result:   {(passed ? "PASS" : "FAIL")}");
        Console.WriteLine();
    }
}

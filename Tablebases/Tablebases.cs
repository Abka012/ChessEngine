using System.Numerics;

public static class Tablebases
{
    public const int MaxPieces = 6;

    private static string? _tablebasePath;

    public static string TablebasePath
    {
        get => _tablebasePath ?? Environment.GetEnvironmentVariable("CHESS_ENGINE_TBS") ?? "tablebases";
        set => _tablebasePath = value;
    }

    public static bool Probe(Position pos, out int wdl, out int dtz)
    {
        wdl = 0;
        dtz = 0;

        int totalPieces = CountPieces(pos);
        if (totalPieces > MaxPieces || totalPieces < 2)
            return false;

        string? tbName = TablebaseName(pos);
        if (tbName == null)
            return false;

        string dir = TablebasePath;
        if (!Directory.Exists(dir))
            return false;

        string wdlPath = Path.Combine(dir, tbName + ".rtbw");
        string dtzPath = Path.Combine(dir, tbName + ".rtbz");

        if (!File.Exists(wdlPath) || !File.Exists(dtzPath))
            return false;

        // Syzygy index calculation + probing not yet implemented.
        // Files are present but we cannot decode positions without the full indexer.
        return false;
    }

    private static int CountPieces(Position pos)
    {
        int count = 0;
        for (int p = 0; p < 12; p++)
            count += BitOperations.PopCount(pos.Pieces[p]);
        return count;
    }

    private static string? TablebaseName(Position pos)
    {
        var white = new List<string>();
        var black = new List<string>();

        for (int sq = 0; sq < 64; sq++)
        {
            Piece p = pos.Squares[sq];
            if (p == Piece.None)
                continue;

            switch (p)
            {
                case Piece.WhiteKing: white.Add("K"); break;
                case Piece.WhiteQueen: white.Add("Q"); break;
                case Piece.WhiteRook: white.Add("R"); break;
                case Piece.WhiteBishop: white.Add("B"); break;
                case Piece.WhiteKnight: white.Add("N"); break;
                case Piece.WhitePawn: white.Add("P"); break;
                case Piece.BlackKing: black.Add("k"); break;
                case Piece.BlackQueen: black.Add("q"); break;
                case Piece.BlackRook: black.Add("r"); break;
                case Piece.BlackBishop: black.Add("b"); break;
                case Piece.BlackKnight: black.Add("n"); break;
                case Piece.BlackPawn: black.Add("p"); break;
            }
        }

        if (white.Count == 0 || black.Count == 0)
            return null;

        white.Sort();
        black.Sort();

        return string.Join("", white) + "v" + string.Join("", black);
    }
}

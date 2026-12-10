using System.Numerics;

/// <summary>
/// Result of a single game played during a match.
/// </summary>
internal sealed class MatchGameOutcome
{
    public string WhiteName = "";
    public string BlackName = "";
    public bool WhiteWin;
    public bool BlackWin;
    public bool Draw;
    public string ResultString = "";
    public string Result = "";
    public string FinalFen = "";
    public string Reason = "";
    public string StartFen = Fen.Initial;
    public List<string> Moves = new();

    /// <summary>
    /// Complete move history from the game's initial position, including moves
    /// that led to the starting FEN. When populated, the PGN exporter can
    /// produce a complete game from move 1.
    /// </summary>
    public List<string> FullMoveHistory = new();

    /// <summary>Search statistics for the engine playing White (Engine A when engineAWhite).</summary>
    public UciEngine.SearchStats? WhiteStats;
    /// <summary>Search statistics for the engine playing Black (Engine B when engineAWhite).</summary>
    public UciEngine.SearchStats? BlackStats;
}

/// <summary>
/// Adjudication helpers for match games: terminal detection, repetition tracking,
/// insufficient material, and result recording.
/// </summary>
internal static class MatchAdjudicator
{
    /// <summary>Check whether the position is terminal (checkmate, stalemate, draw).</summary>
    public static string? CheckTerminal(Position pos, Dictionary<ulong, int> repetition)
    {
        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);

        if (n == 0)
        {
            bool inCheck = Legality.IsInCheck(pos);
            return inCheck ? (pos.WhiteToMove ? "0-1" : "1-0") : "1/2-1/2";
        }

        if (pos.HalfmoveClock >= 100) return "1/2-1/2";

        if (IsInsufficientMaterial(pos)) return "1/2-1/2";

        ulong key = PolyglotHash.Compute(pos);
        if (repetition.TryGetValue(key, out int count) && count >= 3) return "1/2-1/2";

        return null;
    }

    public static void RecordRepetition(Dictionary<ulong, int> repetition, Position pos)
    {
        ulong key = PolyglotHash.Compute(pos);
        repetition[key] = repetition.TryGetValue(key, out int c) ? c + 1 : 1;
    }

    private static bool IsInsufficientMaterial(Position pos)
    {
        int count = 0;
        bool whiteBishop = false, whiteKnight = false;
        bool blackBishop = false, blackKnight = false;

        for (int p = 0; p < 12; p++)
        {
            count += BitOperations.PopCount(pos.Pieces[p]);
            switch ((Piece)p)
            {
                case Piece.WhiteBishop: whiteBishop = true; break;
                case Piece.WhiteKnight: whiteKnight = true; break;
                case Piece.BlackBishop: blackBishop = true; break;
                case Piece.BlackKnight: blackKnight = true; break;
            }
        }

        if (count == 2) return true;
        if (count == 3 && (whiteBishop ^ whiteKnight) && !blackBishop && !blackKnight) return true;
        if (count == 3 && (blackBishop ^ blackKnight) && !whiteBishop && !whiteKnight) return true;
        return false;
    }

    public static void RecordFinish(MatchGameOutcome outcome, string result, Position pos, int ply, string? reason)
    {
        outcome.ResultString = result + (reason is not null ? $" ({reason})" : "");
        outcome.Result = result;
        outcome.FinalFen = Fen.Write(pos);
        outcome.Reason = reason ?? "";
        switch (result)
        {
            case "1-0": outcome.WhiteWin = true; break;
            case "0-1": outcome.BlackWin = true; break;
            default: outcome.Draw = true; break;
        }
    }
}

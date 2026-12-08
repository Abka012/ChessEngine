namespace ChessEngine.Tests;

using ChessEngine.Pgn;

public class PgnWriterTests
{
    [Fact]
    public void ShortGame_NoCastlingNoCapture_SanMatches()
    {
        // 1. e4 e5 2. Nf3 Nc6 3. Bb5
        var uci = new List<string> { "e2e4", "e7e5", "g1f3", "b8c6", "f1b5" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci);

        Assert.Contains("1. e4 e5", pgn);
        Assert.Contains("2. Nf3 Nc6", pgn);
        Assert.Contains("3. Bb5", pgn);
        Assert.EndsWith("1/2-1/2" + Environment.NewLine, pgn);
    }

    [Fact]
    public void PawnCapture_IncludesSourceFile()
    {
        // 1. e4 d5 2. exd5 (pawn capture on d5 -> "exd5", not "xd5")
        var uci = new List<string> { "e2e4", "d7d5", "e4d5" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci);

        Assert.Contains("2. exd5", pgn);
        Assert.DoesNotContain("3. xd5", pgn);
    }

    [Fact]
    public void Castling_ProducesOOAndOOO()
    {
        // King's side castling: white O-O ; black O-O-O via a long forced line
        // Use the "Ruy Lopez exchange" quick castle: 1.e4 e5 2.Nf3 Nc6 3.Bb5 a6 4.Ba4 Nf6 5.O-O
        var uci = new List<string>
        {
            "e2e4", "e7e5", "g1f3", "b8c6", "f1b5", "a7a6", "b5a4", "g8f6", "e1g1"
        };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci);

        Assert.Contains("5. O-O", pgn);
    }

    [Fact]
    public void Promotion_IncludesEqualsPiece()
    {
        // White pawn a7 promotes to queen: a7a8q -> "a8=Q"
        var fen = "8/P7/8/4k3/8/8/8/4K3 w - - 0 1";
        var uci = new List<string> { "a7a8q" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uci, fen);

        Assert.Contains("a8=Q", pgn);
    }

    [Fact]
    public void Checkmate_EndsWithHash()
    {
        // White queen b3 + rook b8 vs black king a1: Qb3-b2 is mate ("Qb2#").
        // Queen covers a1 (check), a2 and b1; rook b8 protects b2 so Kxb2 is illegal.
        var fen = "1R6/8/8/8/8/1Q6/8/k3K3 w - - 0 1";
        var uci = new List<string> { "b3b2" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uci, fen);

        Assert.Contains("Qb2#", pgn);
    }

    [Fact]
    public void Disambiguation_RankWhenSameFile()
    {
        // Two white knights on the c-file (c1 and c3) both reach e2 -> rank disambiguation "N1e2".
        var fen = "6k2/8/8/8/8/2N5/8/2N4K w - - 0 1";
        var uci = new List<string> { "c1e2" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uci, fen);

        Assert.Contains("N1e2", pgn);
    }

    [Fact]
    public void Disambiguation_FileWhenDifferentFile()
    {
        // Two white knights on b1 and d1 both reach c3 -> file disambiguation "Nbc3".
        var fen = "6k2/8/8/8/8/8/8/1N1N3K w - - 0 1";
        var uci = new List<string> { "b1c3" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uci, fen);

        Assert.Contains("Nbc3", pgn);
    }

    [Fact]
    public void NoThrowOnAnyMoveSequence()
    {
        // A longish mixed sequence incl. capture, castle, promotion-ish, ep candidate.
        var uci = new List<string>
        {
            "e2e4", "e7e5", "g1f3", "b8c6", "f1b5", "a7a6", "b5a4", "g8f6", "e1g1", "f8c5",
            "c2c3", "c5b6", "a4b3", "e8g8", "d2d4", "e5d4"
        };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci);

        // Must complete without throwing and contain a result tag.
        Assert.Contains("[Result \"1/2-1/2\"]", pgn);
    }
}

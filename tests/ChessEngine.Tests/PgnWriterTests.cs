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

    [Fact]
    public void CustomFen_EmitsSetUpAndFenTags()
    {
        var fen = "8/P7/8/4k3/8/8/8/4K3 w - - 0 1";
        var uci = new List<string> { "a7a8q" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uci, fen);

        Assert.Contains("[SetUp \"1\"]", pgn);
        Assert.Contains($"[FEN \"{fen}\"]", pgn);
        Assert.Contains("a8=Q", pgn);
    }

    [Fact]
    public void Stalemate_ResultIsHalf()
    {
        // White king e1, queen d1; black king h8 — black has no legal moves
        // but is not in check: stalemate.
        var fen = "7k/8/8/8/8/8/4Q3/4K3 w - - 0 1";
        var uci = new List<string> { };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci, fen);

        Assert.EndsWith("1/2-1/2" + Environment.NewLine, pgn);
    }

    [Fact]
    public void Checkmate_IncludesHash()
    {
        // White queen b3 + rook b8 vs black king a1: Qb3-b2 is mate ("Qb2#").
        var fen = "1R6/8/8/8/8/1Q6/8/k3K3 w - - 0 1";
        var uci = new List<string> { "b3b2" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uci, fen);

        Assert.Contains("Qb2#", pgn);
    }

    [Fact]
    public void Check_IncludesPlus()
    {
        // Discovered check: white bishop e5 blocks the rook e2's attack on the
        // black king e8. Moving the bishop off the e-file (Be5-d6) unmasks the
        // rook check: "Bd6+".
        var fen = "4k3/8/8/4B3/8/8/4R3/4K3 w - - 0 1";
        var uci = new List<string> { "e5d6" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci, fen);

        Assert.Contains("Bd6+", pgn);
    }

    [Fact]
    public void EnPassant_SanIncludesSourceFile()
    {
        // White pawn e5, black pawn d5, black just played d7d5 (EP on d6).
        // Kings added so the position has legal moves. exd6 e.p. -> "exd6".
        var fen = "4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1";
        var uci = new List<string> { "e5d6" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci, fen);

        Assert.Contains("exd6", pgn);
    }

    [Fact]
    public void RoundTrip_StandardPosition_AllMovesLegal()
    {
        var uci = new List<string>
        {
            "e2e4", "e7e5", "g1f3", "b8c6", "f1b5", "a7a6", "b5a4", "g8f6",
            "e1g1", "f8c5", "c2c3", "c5b6", "a4b3", "e8g8", "d2d4", "e5d4"
        };
        AssertRoundTrip("White", "Black", "1/2-1/2", uci);
    }

    [Fact]
    public void RoundTrip_CustomFen_AllMovesLegal()
    {
        var fen = "8/P7/8/4k3/8/8/8/4K3 w - - 0 1";
        var uci = new List<string> { "a7a8q" };
        AssertRoundTrip("White", "Black", "1-0", uci, fen);
    }

    [Fact]
    public void RoundTrip_Checkmate_AllMovesLegal()
    {
        var fen = "1R6/8/8/8/8/1Q6/8/k3K3 w - - 0 1";
        var uci = new List<string> { "b3b2" };
        AssertRoundTrip("White", "Black", "1-0", uci, fen);
    }

    [Fact]
    public void RoundTrip_Disambiguation_AllMovesLegal()
    {
        // Two white knights on c1 and c3 both reach e2 -> "N1e2"
        var fen = "6k2/8/8/8/8/2N5/8/2N4K w - - 0 1";
        var uci = new List<string> { "c1e2" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uci, fen);

        Assert.Contains("N1e2", pgn);
        AssertRoundTrip("White", "Black", "1-0", uci, fen);
    }

    [Fact]
    public void IllegalMove_ThrowsInsteadOfQuestionMark()
    {
        var fen = "8/8/8/8/8/8/8/8 w - - 0 1"; // empty board: no legal moves
        var uci = new List<string> { "e2e4" };

        Assert.Throws<InvalidOperationException>(() =>
            PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci, fen));
    }

    [Fact]
    public void FromUci_RejectsIllegalMoves()
    {
        Position pos = Fen.Parse(Fen.Initial);

        // e2e4 is legal from the start position.
        Move legal = Move.FromUci("e2e4", pos);
        Assert.Equal("e2e4", legal.ToUci());

        // e2e3 is legal too.
        Move legal2 = Move.FromUci("e2e3", pos);
        Assert.Equal("e2e3", legal2.ToUci());

        // A move that isn't legal from the start position.
        Assert.Throws<FormatException>(() => Move.FromUci("e2e5", pos));
    }

    [Fact]
    public void CustomFen_WhiteToMove_StartsAtFenFullmove()
    {
        // FEN starts at move 4, White to move.
        // Position: white pawn e4, black pawn d5, white bishop f1, knight g1.
        // Legal: f1b5 (bishop to b5, gives check on e8).
        var fen = "rnbqkbnr/pp2pppp/3p4/8/3pP3/5N2/PPP2PPP/RNBQKB1R w KQkq - 0 4";
        var uci = new List<string> { "f1b5", "b8c6" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci, fen);

        // Bb5+ gives check on the e8 king.
        Assert.Contains("4. Bb5+ Nc6", pgn);
        Assert.Contains("[SetUp \"1\"]", pgn);
        Assert.Contains($"[FEN \"{fen}\"]", pgn);
    }

    [Fact]
    public void CustomFen_BlackToMove_UsesEllipsisNotation()
    {
        // FEN starts at move 4, Black to move.
        // Same position but Black to move. Legal: g8f6 (knight to f6).
        var fen = "rnbqkbnr/pp2pppp/3p4/8/3pP3/5N2/PPP2PPP/RNBQKB1R b KQkq - 0 4";
        var uci = new List<string> { "g8f6", "f1b5" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci, fen);

        // Black moves first: "4... Nf6", then "5. Bb5+" (check on e8).
        Assert.Contains("4... Nf6", pgn);
        Assert.Contains("5. Bb5+", pgn);
    }

    [Fact]
    public void CustomFen_FullmoveIncrementsAfterBlack()
    {
        // FEN starts at move 4, White to move. Three moves:
        //   4. Bb5+ Nc6   5. Nb1c3
        var fen = "rnbqkbnr/pp2pppp/3p4/8/3pP3/5N2/PPP2PPP/RNBQKB1R w KQkq - 0 4";
        var uci = new List<string> { "f1b5", "b8c6", "b1c3" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci, fen);

        Assert.Contains("4. Bb5+ Nc6", pgn);
        Assert.Contains("5. Nc3", pgn);
    }

    [Fact]
    public void CustomFen_EndsOnWhiteMove_ClosesLine()
    {
        // FEN starts at move 4, White to move. Only one move (White), so line
        // ends after White's move without a Black response.
        var fen = "rnbqkbnr/pp2pppp/3p4/8/3pP3/5N2/PPP2PPP/RNBQKB1R w KQkq - 0 4";
        var uci = new List<string> { "f1b5" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uci, fen);

        Assert.Contains("4. Bb5+", pgn);
        Assert.EndsWith("1-0" + Environment.NewLine, pgn);
    }

    [Fact]
    public void StandardPosition_StartsAtMove1()
    {
        var uci = new List<string> { "e2e4", "e7e5" };
        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uci);

        Assert.Contains("1. e4 e5", pgn);
        Assert.DoesNotContain("[SetUp", pgn);
        Assert.DoesNotContain("[FEN", pgn);
    }

    private static void AssertRoundTrip(
        string whiteName,
        string blackName,
        string result,
        List<string> uciMoves,
        string initialFen = Fen.Initial)
    {
        string pgn = PgnWriter.WriteGame(whiteName, blackName, result, uciMoves, initialFen);
        PgnReader.ParsedGame parsed = PgnReader.Parse(pgn);

        Position expected = Fen.Parse(initialFen);
        foreach (string uci in uciMoves)
        {
            Assert.True(Move.TryFromUci(uci, expected, out Move move), $"Illegal move {uci} at {Fen.Write(expected)}");
            expected.MakeMove(move);
        }

        Assert.Equal(uciMoves.Count, parsed.Moves.Count);
        for (int i = 0; i < uciMoves.Count; i++)
            Assert.Equal(uciMoves[i], parsed.Moves[i]);
    }

    [Fact]
    public void StandardOpening_WithVerifiedHistory_StartsAtMove1()
    {
        // Scotch opening history: 1.e4 e5 2.Nf3 Nc6 3.d4 exd4, then 4.Nxd4
        string fen = MatchRunner.DefaultOpenings[0];
        string[] history = MatchRunner.DefaultOpeningMoves[0]!.ToArray();
        var uciMoves = new List<string> { "f3d4" };

        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen, history.ToList());

        // History replays from Fen.Initial, so no SetUp/FEN headers and numbering starts at 1.
        Assert.DoesNotContain("[SetUp", pgn);
        Assert.DoesNotContain("[FEN", pgn);
        Assert.Contains("1. e4 e5", pgn);
        Assert.Contains("2. Nf3 Nc6", pgn);
        Assert.Contains("3. d4 exd4", pgn);
        Assert.Contains("4. Nxd4", pgn);
    }

    [Fact]
    public void CustomFen_WithoutHistory_UsesSetUpAndFenHeaders()
    {
        string fen = "r1bqkbnr/pppp1ppp/2n5/8/3pP3/5N2/PPP2PPP/RNBQKB1R w KQkq - 0 4";
        var uciMoves = new List<string> { "f3d4" };

        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen);

        Assert.Contains("[SetUp \"1\"]", pgn);
        Assert.Contains($"[FEN \"{fen}\"]", pgn);
        // Numbering starts from the FEN's fullmove counter (4).
        Assert.Contains("4. Nxd4", pgn);
    }

    [Fact]
    public void CustomFen_WithValidHistory_ReplaysFromInitial()
    {
        // A custom FEN reached by a known 3-ply sequence: 1.e4 e5 2.Nf3 (black to move).
        string fen = "rnbqkbnr/pppp1ppp/8/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R b KQkq - 1 2";
        string[] history = { "e2e4", "e7e5", "g1f3" };
        var uciMoves = new List<string> { "g8f6" };

        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen, history.ToList());

        // History replays from Fen.Initial, so no SetUp/FEN headers.
        Assert.DoesNotContain("[SetUp", pgn);
        Assert.DoesNotContain("[FEN", pgn);
        Assert.Contains("1. e4 e5", pgn);
        Assert.Contains("2. Nf3 Nf6", pgn);
    }

    [Fact]
    public void CustomFen_WithInvalidHistory_FallsBackToFenBased()
    {
        // History (3 plies ending on Black's turn) doesn't match a White-to-move FEN.
        string fen = "rnbqkbnr/pppp1ppp/8/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R w KQkq - 1 2";
        var badHistory = new List<string> { "e2e4", "e7e5", "g1f3" };
        // From the initial position (white to move), Nc3 is legal.
        var uciMoves = new List<string> { "b1c3" };

        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen, badHistory);

        Assert.Contains("[SetUp \"1\"]", pgn);
        Assert.Contains($"[FEN \"{fen}\"]", pgn);
        // Numbering starts from the FEN's fullmove counter (2), White to move.
        Assert.Contains("2. Nc3", pgn);
    }
}

namespace ChessEngine.Tests;

public class SearchTests
{
    // Scores are pinned to the current evaluation terms. They changed when
    // holes stopped counting occupied squares and were scaled by game phase.
    [Theory]
    [InlineData("q3k3/8/8/8/8/8/8/R3K3 w - - 0 1", 664)]
    [InlineData("4k3/3p4/8/8/8/8/8/3QK3 w - - 0 1", 844)]
    [InlineData("k7/4P3/8/8/8/8/8/4K3 w - - 0 1", 1049)]
    [InlineData("4k3/8/8/8/8/8/4P3/4K3 b - - 0 1", -115)]
    public void Quiescence_ReturnsExpectedScore(string fen, int expected)
    {
        Position pos = Fen.Parse(fen);
        string before = Fen.Write(pos);

        // depth 0 -> Negamax immediately calls Quiescence
        int score = Search.SearchPosition(pos, 0);

        Assert.Equal(expected, score);
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Theory]
    [InlineData(1, 140)]
    [InlineData(2, 135)]
    [InlineData(3, 160)]
    [InlineData(4, 160)]
    public void Search_ReturnsExpectedScoreAtDepth(int depth, int expected)
    {
        Position pos = Fen.Parse("4k3/8/8/8/8/8/4P3/4K3 w - - 0 1");
        string before = Fen.Write(pos);

        int score = Search.SearchPosition(pos, depth);

        Assert.Equal(expected, score);
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Fact]
    public void Search_DoesNotMutateInitialPosition()
    {
        Position pos = Fen.Parse(Fen.Initial);
        string before = Fen.Write(pos);

        Search.SearchPosition(pos, 3);

        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Fact]
    public void Search_Stalemate_ReturnsDraw()
    {
        // White: Ka6, Qb6 | Black: Ka8 — black to move is NOT in check but has
        // no legal moves (a7/b7/b8 all controlled by Qb6), so it's a stalemate.
        Position pos = Fen.Parse("k7/8/KQ6/8/8/8/8/8 b - - 0 1");
        string before = Fen.Write(pos);

        // Black to move — stalemate → score 0 (draw).
        int score = Search.SearchPosition(pos, 3);

        Assert.Equal(0, score);
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Fact]
    public void Search_MateIn1_ReturnsMateScore()
    {
        // White: Ka6, Qb5 | Black: Ka8 — White to move plays Qa7# (queen on a7
        // is protected by Ka6, black king has no escape) → mate in 1.
        Position pos = Fen.Parse("k7/8/K7/1Q6/8/8/8/8 w - - 0 1");
        string before = Fen.Write(pos);

        int score = Search.SearchPosition(pos, 1);

        // Mate score is near +Mate (990_000) from the winning side's perspective.
        Assert.True(score > 900_000, $"Expected mate score, got {score}");
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Fact]
    public void Search_MateIn1_BestMoveIsMate()
    {
        Position pos = Fen.Parse("k7/8/K7/1Q6/8/8/8/8 w - - 0 1");
        var result = Search.Think(pos, new SearchLimits { MaxDepth = 1 });

        // Both Qa7# (b5a7) and Qb7# (b5b7) are checkmate; accept either.
        Assert.True(result.BestMove.ToUci() is "b5a7" or "b5b7",
            $"Expected mate move b5a7 or b5b7, got {result.BestMove}");
    }

    [Fact]
    public void MakeUnmake_EnPassant_RestoresPosition()
    {
        Position pos = Fen.Parse("8/8/8/8/8/8/8/8 w - - 0 1");
        // Set up an en passant position: white pawn e5, black pawn d5, EP square d6.
        // Black just played d7-d5 (double push), white can capture exd6 ep.
        pos = Fen.Parse("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1");
        // White pawn e5, black pawn d5, EP square d6. White to move can capture dxe6.
        string before = Fen.Write(pos);

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);
        bool foundEp = false;
        for (int i = 0; i < n; i++)
        {
            if (legal[i].Flag == MoveFlag.EnPassant)
            {
                foundEp = true;
                pos.MakeMove(legal[i]);
                pos.UnmakeMove(legal[i]);
                break;
            }
        }

        Assert.True(foundEp, "No en passant move generated");
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Fact]
    public void MakeUnmake_Castling_RestoresPosition()
    {
        Position pos = Fen.Parse("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");
        string before = Fen.Write(pos);

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);
        bool foundCastle = false;
        for (int i = 0; i < n; i++)
        {
            if (legal[i].Flag == MoveFlag.KingsideCastle || legal[i].Flag == MoveFlag.QueensideCastle)
            {
                foundCastle = true;
                pos.MakeMove(legal[i]);
                pos.UnmakeMove(legal[i]);
                break;
            }
        }

        Assert.True(foundCastle, "No castling move generated");
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Fact]
    public void Position_Hash_RestoresAfterMakeUnmake()
    {
        Position pos = Fen.Parse(Fen.Initial);
        ulong before = pos.Hash;

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);
        // Play a few plies including a capture and castle-like move, then unwind.
        var moves = new List<Move>();
        for (int i = 0; i < Math.Min(n, 4); i++)
        {
            pos.MakeMove(legal[i]);
            moves.Add(legal[i]);
            n = LegalMoveGenerator.Generate(pos, legal);
        }

        Assert.NotEqual(before, pos.Hash);

        for (int i = moves.Count - 1; i >= 0; i--)
            pos.UnmakeMove(moves[i]);

        Assert.Equal(before, pos.Hash);
        Assert.Equal(Fen.Initial, Fen.Write(pos));
    }
}

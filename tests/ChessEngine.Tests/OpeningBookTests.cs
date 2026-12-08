namespace ChessEngine.Tests;

public class OpeningBookTests
{
    [Fact]
    public void PolyglotHash_InitialPosition_MatchesStandardKey()
    {
        Position pos = Fen.Parse(Fen.Initial);

        ulong key = PolyglotHash.Compute(pos);

        Assert.Equal(0x463B96181691FC9CUL, key);
    }

    [Fact]
    public void Book_LoadDefault_UsesBookBin()
    {
        string? path = OpeningBook.LoadDefault();

        Assert.NotNull(path);
        Assert.EndsWith("book.bin", path);

        var book = new OpeningBook();
        book.Load(path!);

        Assert.True(book.IsLoaded);
        Assert.True(book.Count > 0);
    }

    [Fact]
    public void Book_ProbeInitialPosition_ReturnsBookMove()
    {
        string? bookPath = OpeningBook.LoadDefault();
        Assert.NotNull(bookPath);

        var book = new OpeningBook();
        book.Load(bookPath);

        Position pos = Fen.Parse(Fen.Initial);

        var probe = book.Probe(pos);

        Assert.True(probe.HasValue, "Expected a book move at the initial position");

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            if (legal[i] == probe.Value.move)
            {
                found = true;
                break;
            }
        }

        Assert.True(found, $"Book move {probe.Value.move.ToUci()} is not legal at the initial position");
        Assert.Contains(probe.Value.move.ToUci(), new[] { "e2e4", "d2d4" });
    }

    [Fact]
    public void Hash_Incremental_RoundTripsOnMakeUnmake()
    {
        Position pos = Fen.Parse(Fen.Initial);
        ulong before = pos.Hash;

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);
        // Play a few plies, then unwind them all.
        var moves = new List<Move>();
        for (int i = 0; i < Math.Min(n, 6); i++)
        {
            pos.MakeMove(legal[i]);
            moves.Add(legal[i]);
            n = LegalMoveGenerator.Generate(pos, legal);
        }

        ulong mid = pos.Hash;
        Assert.NotEqual(before, mid); // position changed

        for (int i = moves.Count - 1; i >= 0; i--)
            pos.UnmakeMove(moves[i]);

        Assert.Equal(before, pos.Hash);
        Assert.Equal(Fen.Initial, Fen.Write(pos));
    }

    [Fact]
    public void Hash_Incremental_MatchesComputedHash()
    {
        Position pos = Fen.Parse(Fen.Initial);

        Span<Move> legal = stackalloc Move[256];
        // Play a short sequence including castling, capture, promotion-ish, ep.
        string[] sequence = { "e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "g8f6", "d2d4", "e5d4" };
        foreach (string uci in sequence)
        {
            Move.TryFromUci(uci, pos, out Move m);
            pos.MakeMove(m);
        }

        Assert.Equal(PolyglotHash.Compute(pos), pos.Hash);
    }
}

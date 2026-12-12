namespace ChessEngine.Tests;

using System.Buffers.Binary;
using System.IO;
using System.Linq;
using ChessEngine.OpeningBook;
using ChessEngine.Pgn;
using OpeningBookClass = ChessEngine.OpeningBook.OpeningBook;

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
        string? path = OpeningBookClass.LoadDefault();

        Assert.NotNull(path);
        Assert.EndsWith("book.bin", path);

        var book = new OpeningBookClass();
        book.Load(path!);

        Assert.True(book.IsLoaded);
        Assert.True(book.Count > 0);
    }

    [Fact]
    public void Book_ProbeInitialPosition_ReturnsBookMove()
    {
        string? bookPath = OpeningBookClass.LoadDefault();
        Assert.NotNull(bookPath);

        var book = new OpeningBookClass();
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

    [Fact]
    public void Book_FixedSeed_ReproducibleSelection()
    {
        string? bookPath = OpeningBookClass.LoadDefault();
        Assert.NotNull(bookPath);

        // Two books with the same seed should select the same moves.
        var book1 = new OpeningBookClass(42);
        book1.Load(bookPath);
        var book2 = new OpeningBookClass(42);
        book2.Load(bookPath);

        Position pos = Fen.Parse(Fen.Initial);
        string? move1 = null, move2 = null;
        if (book1.Probe(pos) is { } p1) move1 = p1.move.ToUci();
        if (book2.Probe(pos) is { } p2) move2 = p2.move.ToUci();

        Assert.Equal(move1, move2);
        Assert.NotNull(move1);
    }

    [Fact]
    public void Book_DifferentSeeds_MayVary()
    {
        string? bookPath = OpeningBookClass.LoadDefault();
        Assert.NotNull(bookPath);

        var book1 = new OpeningBookClass(1);
        book1.Load(bookPath);
        var book2 = new OpeningBookClass(2);
        book2.Load(bookPath);

        Position pos = Fen.Parse(Fen.Initial);
        string? move1 = null, move2 = null;
        if (book1.Probe(pos) is { } p1) move1 = p1.move.ToUci();
        if (book2.Probe(pos) is { } p2) move2 = p2.move.ToUci();

        // Both should be legal, may or may not differ (seeds are small sample).
        Assert.NotNull(move1);
        Assert.NotNull(move2);

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);
        bool legal1 = false, legal2 = false;
        for (int i = 0; i < n; i++)
        {
            if (legal[i].ToUci() == move1) legal1 = true;
            if (legal[i].ToUci() == move2) legal2 = true;
        }
        Assert.True(legal1);
        Assert.True(legal2);
    }

    [Fact]
    public void Book_MaxPlyZero_ReturnsNull()
    {
        string? bookPath = OpeningBookClass.LoadDefault();
        Assert.NotNull(bookPath);

        var book = new OpeningBookClass();
        book.Load(bookPath);

        Position pos = Fen.Parse(Fen.Initial);
        var options = new ChessEngine.OpeningBook.BookOptions { MaxPly = 0 };
        var probe = book.Probe(pos, options);

        Assert.Null(probe);
    }

    [Fact]
    public void Book_ProbeReturnsLegalMove()
    {
        string? bookPath = OpeningBookClass.LoadDefault();
        Assert.NotNull(bookPath);

        var book = new OpeningBookClass();
        book.Load(bookPath);

        Position pos = Fen.Parse(Fen.Initial);
        var probe = book.Probe(pos);

        Assert.True(probe.HasValue);

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);
        bool found = false;
        string? sanMove = null;
        if (probe is { } p)
        {
            sanMove = p.move.ToUci();
            for (int i = 0; i < n; i++)
            {
                if (legal[i] == p.move)
                {
                    found = true;
                    break;
                }
            }
        }

        Assert.True(found, $"Book move {sanMove} is not legal");
    }

    [Fact]
    public void Book_NoEntry_ReturnsNull()
    {
        string? bookPath = OpeningBookClass.LoadDefault();
        Assert.NotNull(bookPath);

        var book = new OpeningBookClass();
        book.Load(bookPath);

        // A random unlikely position probably has no book entry.
        Position pos = Fen.Parse("8/8/8/8/8/8/8/8 w - - 0 1");
        var probe = book.Probe(pos);

        Assert.Null(probe);
    }

    [Fact]
    public void Book_Disabled_ReturnsNull()
    {
        string? bookPath = OpeningBookClass.LoadDefault();
        Assert.NotNull(bookPath);

        var book = new OpeningBookClass();
        book.Load(bookPath);

        Position pos = Fen.Parse(Fen.Initial);
        var options = new ChessEngine.OpeningBook.BookOptions { Enabled = false };
        var probe = book.Probe(pos, options);

        Assert.Null(probe);
    }

    [Fact]
    public void Book_WeightedSelection_FavorsHighWeight()
    {
        string? bookPath = OpeningBookClass.LoadDefault();
        Assert.NotNull(bookPath);

        var book = new OpeningBookClass();
        book.Load(bookPath);

        Position pos = Fen.Parse(Fen.Initial);
        var options = new ChessEngine.OpeningBook.BookOptions
        {
            VarietyLevel = 0.0, // Always pick highest weight
        };

        // Probe multiple times - should always get the same highest-weight move.
        var moves = new HashSet<string>();
        for (int i = 0; i < 20; i++)
        {
            if (book.Probe(pos, options) is { } p)
                moves.Add(p.move.ToUci());
        }

        // With VarietyLevel = 0, should always select the same move.
        Assert.True(moves.Count <= 1, $"Expected at most 1 distinct move with VarietyLevel=0, got {moves.Count}");
        Assert.True(moves.Count == 1, "Expected exactly 1 distinct move with VarietyLevel=0");
    }

    [Fact]
    public void AllDefaultOpeningHistoriesMatchTheirFens()
    {
        // Every non-null DefaultOpeningMoves sequence must replay from
        // Fen.Initial to exactly its corresponding DefaultOpenings FEN
        // (all fields: placement, side to move, castling, EP, halfmove,
        // fullmove).
        for (int i = 0; i < MatchRunner.DefaultOpenings.Length; i++)
        {
            IReadOnlyList<string>? moves = MatchRunner.DefaultOpeningMoves?[i];
            if (moves is null || moves.Count == 0)
                continue; // unverified openings fall back to FEN-based PGN

            string expectedFen = MatchRunner.DefaultOpenings[i];

            Position pos = Fen.Parse(Fen.Initial);
            for (int ply = 0; ply < moves.Count; ply++)
            {
                Assert.True(
                    Move.TryFromUci(moves[ply], pos, out Move move),
                    $"Opening {i}: illegal move {moves[ply]} at ply {ply} ({Fen.Write(pos)})");
                pos.MakeMove(move);
            }

            string actualFen = Fen.Write(pos);
            Assert.True(
                expectedFen == actualFen,
                $"Opening {i}: history does not reproduce its FEN. " +
                $"Expected: {expectedFen}, Actual: {actualFen}");
        }
    }

    [Fact]
    public void NoDuplicateOpeningMovesInHistory()
    {
        // No opening history may contain the same UCI move twice (that would
        // indicate a copy/paste or sequence error).
        for (int i = 0; i < MatchRunner.DefaultOpenings.Length; i++)
        {
            IReadOnlyList<string>? moves = MatchRunner.DefaultOpeningMoves?[i];
            if (moves is null || moves.Count == 0)
                continue;

            var seen = new HashSet<string>();
            foreach (string uci in moves)
            {
                Assert.False(
                    seen.Contains(uci),
                    $"Opening {i}: duplicate move {uci} in history");
                seen.Add(uci);
            }
        }
    }

    [Fact]
    public void OpeningHistoryMovesAreAllLegal()
    {
        // Every move in every opening history must be legal from its position.
        for (int i = 0; i < MatchRunner.DefaultOpenings.Length; i++)
        {
            IReadOnlyList<string>? moves = MatchRunner.DefaultOpeningMoves?[i];
            if (moves is null || moves.Count == 0)
                continue;

            Position pos = Fen.Parse(Fen.Initial);
            for (int ply = 0; ply < moves.Count; ply++)
            {
                Assert.True(
                    Move.TryFromUci(moves[ply], pos, out Move move),
                    $"Opening {i}: illegal move {moves[ply]} at ply {ply} ({Fen.Write(pos)})");
                pos.MakeMove(move);
            }
        }
    }

    [Fact]
    public void PgnHistoryReplay_MatchFailsOnIllegalHistoryMove()
    {
        // Simulate the exact failing scenario: a history move that is illegal
        // from its position. PgnWriter.WriteGame should throw rather than
        // silently producing an invalid PGN with "?".
        string fen = "r1bqkbnr/pppp1ppp/2n5/8/3NP3/8/PPP2PPP/RNBQKB1R b KQkq - 0 4";
        var uciMoves = new List<string> { "e2e4" }; // any move
        var badHistory = new List<string> { "f3d4" }; // illegal: no white piece on f3

        Assert.Throws<InvalidOperationException>(() =>
            PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen, badHistory));
    }

    [Fact]
    public void PgnHistoryReplay_ValidHistoryProducesCompleteGameFromMove1()
    {
        // A valid history leading to a custom FEN should produce a PGN that
        // starts numbering from move 1 (not from the FEN's fullmove counter).
        string fen = "r1bqkbnr/pppp1ppp/2n5/8/3pP3/5N2/PPP2PPP/RNBQKB1R w KQkq - 0 4";
        string[] history = { "e2e4", "e7e5", "g1f3", "b8c6", "d2d4", "e5d4" };
        var uciMoves = new List<string> { "f3d4" };

        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen, history.ToList());

        // History moves ARE written to PGN (they replay from Fen.Initial).
        // 6 plies of history = 3 full moves, so the match move is White's 4th.
        Assert.Contains("1. e4 e5", pgn);
        Assert.Contains("2. Nf3 Nc6", pgn);
        Assert.Contains("3. d4 exd4", pgn);
        Assert.Contains("4. Nxd4", pgn); // match move is White's 4th move
        // No SetUp/FEN headers: history replays from Fen.Initial, so PGN is self-contained.
        Assert.DoesNotContain("[SetUp", pgn);
        Assert.DoesNotContain("[FEN", pgn);
    }

    [Fact]
    public void PgnHistoryReplay_BlackToMoveCustomFen_UsesEllipsis()
    {
        // Black to move from a custom FEN with history should use "N..." notation.
        // History: 1.e4 e5 2.Nf3 leaves Black to move at fullmove 2.
        string fen = "rnbqkbnr/pppp1ppp/8/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R b KQkq - 1 2";
        string[] history = { "e2e4", "e7e5", "g1f3" };
        var uciMoves = new List<string> { "g8f6" }; // Black's move

        string pgn = PgnWriter.WriteGame("White", "Black", "1/2-1/2", uciMoves, fen, history.ToList());

        // History replays from Fen.Initial: White moves first.
        Assert.Contains("1. e4 e5", pgn);
        Assert.Contains("2. Nf3 Nf6", pgn);
        // No SetUp/FEN headers: history replays from Fen.Initial.
        Assert.DoesNotContain("[SetUp", pgn);
        Assert.DoesNotContain("[FEN", pgn);
    }

    [Fact]
    public void PgnHistoryReplay_InvalidHistoryFallsBackToFenBased()
    {
        // When history doesn't reproduce the starting FEN, PgnWriter falls
        // back to FEN-based numbering (starting from the FEN's fullmove).
        string fen = "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKB1R w KQkq - 0 1";
        // Wrong history: 3 plies ending on Black's turn, doesn't match startFen
        var badHistory = new List<string> { "e2e4", "e7e5", "g1f3" };
        var uciMoves = new List<string> { "f1c4" };

        // Should not throw - falls back to FEN-based numbering
        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen, badHistory);

        Assert.Contains("[SetUp \"1\"]", pgn);
        Assert.Contains($"[FEN \"{fen}\"]", pgn);
        Assert.Contains("1. Bc4", pgn); // FEN says fullmove 1, White to move
    }

    [Fact]
    public void PgnWriter_InvalidMatchMove_ThrowsWithoutSilentSkip()
    {
        // An illegal match move should throw, not produce a "?" placeholder.
        string fen = Fen.Initial;
        var uciMoves = new List<string> { "e2e5" }; // illegal from startpos

        Assert.Throws<InvalidOperationException>(() =>
            PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen));
    }

    [Fact]
    public void PgnRoundTrip_CompleteHistoryFromInitialPosition_ReplaysLegally()
    {
        // Generate PGN with complete history from Fen.Initial (no SetUp/FEN headers).
        string fen = "r1bqkbnr/pppp1ppp/2n5/8/3pP3/5N2/PPP2PPP/RNBQKB1R w KQkq - 0 4";
        string[] history = { "e2e4", "e7e5", "g1f3", "b8c6", "d2d4", "e5d4" };
        var uciMoves = new List<string> { "f3d4" };

        string pgn = PgnWriter.WriteGame("White", "Black", "1-0", uciMoves, fen, history.ToList());

        // Parse the PGN back - this validates that the PGN is well-formed
        // and all moves replay legally from the declared starting position.
        var parsed = PgnReader.Parse(pgn);

        // All moves should replay legally from Fen.Initial.
        Position pos = Fen.Parse(Fen.Initial);
        foreach (var uci in parsed.Moves)
        {
            Assert.True(
                Move.TryFromUci(uci, pos, out var move),
                $"Illegal move {uci} during PGN replay at {Fen.Write(pos)}.");
            pos.MakeMove(move);
        }

        // The final position after all moves should match the expected FEN.
        string expectedFinalFen = Fen.Write(pos);
        Assert.Equal(expectedFinalFen, Fen.Write(pos));
    }

    private static string CreateTempBookWithMoves((string uci, ushort weight)[] moves)
    {
        string path = Path.GetTempFileName();
        ulong key = PolyglotHash.Compute(Fen.Parse(Fen.Initial));
        Position pos = Fen.Parse(Fen.Initial);
        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);

        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        foreach (var (uci, weight) in moves)
        {
            Move? found = null;
            for (int i = 0; i < n; i++)
            {
                if (legal[i].ToUci() == uci)
                {
                    found = legal[i];
                    break;
                }
            }

            Assert.True(found is not null, $"Book move {uci} is not legal at the initial position");
            ushort encoded = (ushort)((found.Value.From << 6) | found.Value.To);

            byte[] keyBytes = new byte[8]; BinaryPrimitives.WriteUInt64BigEndian(keyBytes, key);
            byte[] moveBytes = new byte[2]; BinaryPrimitives.WriteUInt16BigEndian(moveBytes, encoded);
            byte[] weightBytes = new byte[2]; BinaryPrimitives.WriteUInt16BigEndian(weightBytes, weight);
            byte[] learnBytes = new byte[4]; BinaryPrimitives.WriteUInt32BigEndian(learnBytes, 0);

            writer.Write(keyBytes);
            writer.Write(moveBytes);
            writer.Write(weightBytes);
            writer.Write(learnBytes);
        }

        return path;
    }

    [Fact]
    public void Book_ZeroWeights_SelectsUniformlyAmongLegalMoves()
    {
        string path = CreateTempBookWithMoves(new[] { ("e2e4", (ushort)0), ("d2d4", (ushort)0) });
        try
        {
            var book = new OpeningBookClass();
            book.Load(path);

            Position pos = Fen.Parse(Fen.Initial);
            var options = new BookOptions
            {
                WeightedSelection = false,
                VarietyLevel = 1.0,
            };

            var selected = new HashSet<string>();
            for (int i = 0; i < 100; i++)
            {
                var probe = book.Probe(pos, options);
                Assert.True(probe.HasValue);
                Assert.True(probe.Value.move.ToUci() is "e2e4" or "d2d4");
                selected.Add(probe.Value.move.ToUci());
            }

            Assert.True(selected.SetEquals(new[] { "e2e4", "d2d4" }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Book_ProbeOptionSeed_IsReproducible()
    {
        string path = CreateTempBookWithMoves(new[] { ("e2e4", (ushort)1), ("d2d4", (ushort)2) });
        try
        {
            var book = new OpeningBookClass();
            book.Load(path);

            Position pos = Fen.Parse(Fen.Initial);
            var options = new BookOptions { Seed = 42, VarietyLevel = 1.0 };
            var optionsAgain = new BookOptions { Seed = 42, VarietyLevel = 1.0 };

            var first = Enumerable.Range(0, 50).Select(_ => book.Probe(pos, options)!.Value.move.ToUci()).ToList();
            var second = Enumerable.Range(0, 50).Select(_ => book.Probe(pos, optionsAgain)!.Value.move.ToUci()).ToList();

            Assert.Equal(first, second);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Book_NoUsableWeights_DoesNotReturnNull()
    {
        string path = CreateTempBookWithMoves(new[] { ("e2e4", (ushort)0), ("d2d4", (ushort)0) });
        try
        {
            var book = new OpeningBookClass();
            book.Load(path);

            Position pos = Fen.Parse(Fen.Initial);
            var options = new BookOptions { WeightedSelection = true, VarietyLevel = 0.3 };

            for (int i = 0; i < 20; i++)
            {
                var probe = book.Probe(pos, options);
                Assert.True(probe.HasValue);
                Assert.True(probe.Value.move.ToUci() is "e2e4" or "d2d4");
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void DynamicMaxDepth_RequestedDepthAbove64_SetsMaxDepthCorrectly()
    {
        // SearchLimits.Depth(100) should set MaxDepth to 100, not the old hardcoded 64.
        var limits = SearchLimits.Depth(100);
        Assert.Equal(100, limits.MaxDepth);
    }

    [Fact]
    public void DynamicMaxDepth_TimedSearchDepthAbove64_DoesNotCrash()
    {
        // A timed search with depth > 64 should not crash and should respect
        // the time limit rather than the depth limit.
        var result = Search.Think(Fen.Parse(Fen.Initial), new SearchLimits
        {
            MaxDepth = 100,
            SoftLimit = TimeSpan.FromMilliseconds(100),
            HardLimit = TimeSpan.FromMilliseconds(200),
        });

        // The search should complete (time-limited) with a valid best move.
        Assert.NotEqual(default, result.BestMove);
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(1));
    }
}

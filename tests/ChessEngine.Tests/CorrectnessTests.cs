using System.Diagnostics;

namespace ChessEngine.Tests;

public class CorrectnessTests
{
    // Known Polyglot keys from the python-chess reference vectors. The f7f5
    // entry includes an en-passant file only because a white pawn can capture
    // on f6.
    [Fact]
    public void Hash_Incremental_MatchesPolyglotReferenceVectors()
    {
        (string Uci, ulong Key)[] vectors =
        {
            ("e2e4", 0x823C9B50FD114196UL),
            ("d7d5", 0x0756B94461C50FB0UL),
            ("e4e5", 0x662FAFB965DB29D4UL),
            ("f7f5", 0x22A48B5A8E47FF78UL),
            ("e1e2", 0x652A607CA3F242C1UL),
            ("e8f7", 0x00FDD303C946BDD9UL),
        };

        Position pos = Fen.Parse(Fen.Initial);
        foreach (var (uci, expected) in vectors)
        {
            Assert.True(Move.TryFromUci(uci, pos, out Move move), $"Move {uci} is not legal");
            pos.MakeMove(move);

            Assert.Equal(expected, pos.Hash);
            Assert.Equal(PolyglotHash.Compute(pos), pos.Hash);
        }
    }

    [Fact]
    public void Hash_Incremental_MatchesCompute_DuringRandomPlayout()
    {
        var rng = new Random(0xC0FFEE);
        Position pos = Fen.Parse(Fen.Initial);
        var played = new List<Move>();
        Span<Move> moves = stackalloc Move[256];

        // The position keeps its undo stack (1024 entries), so leave room to
        // unwind every move afterwards.
        for (int ply = 0; ply < 900; ply++)
        {
            Assert.Equal(PolyglotHash.Compute(pos), pos.Hash);

            int n = LegalMoveGenerator.Generate(pos, moves);
            if (n == 0)
                break;

            Move move = moves[rng.Next(n)];
            pos.MakeMove(move);
            played.Add(move);
            pos.Validate();
        }

        for (int i = played.Count - 1; i >= 0; i--)
        {
            pos.UnmakeMove(played[i]);
            Assert.Equal(PolyglotHash.Compute(pos), pos.Hash);
        }
    }

    [Fact]
    public void Hash_DoublePush_WithoutCapture_DoesNotAddEnPassantKey()
    {
        Position pos = Fen.Parse(Fen.Initial);
        Assert.True(Move.TryFromUci("e2e4", pos, out Move move));

        pos.MakeMove(move);

        Assert.Equal(4, pos.EpSquare & 7); // e-file
        Assert.Equal(0x823C9B50FD114196UL, pos.Hash);
    }

    [Fact]
    public void Hash_DoublePush_WithCapture_AddsEnPassantKey()
    {
        // Black pawn e7-e5 creates an EP square on e6 that a white pawn on d5
        // can capture to; the incremental key must include the e-file key.
        Position pos = Fen.Parse("k7/4p3/8/3P4/8/8/8/7K b - - 0 1");
        Assert.True(Move.TryFromUci("e7e5", pos, out Move move));

        pos.MakeMove(move);

        Assert.Equal("e6", SquareName(pos.EpSquare));
        Assert.Equal(PolyglotHash.Compute(pos), pos.Hash);

        // Same board position without the EP square must have a different key.
        Position noEp = Fen.Parse("k7/8/8/3Pp3/8/8/8/7K w - - 0 2");
        Assert.NotEqual(noEp.Hash, pos.Hash);
    }

    [Fact]
    public void Hash_Promotion_MatchesCompute()
    {
        Position pos = Fen.Parse("4k3/P7/8/8/8/8/8/4K3 w - - 0 1");
        Assert.True(Move.TryFromUci("a7a8q", pos, out Move move));

        pos.MakeMove(move);

        Assert.Equal(PolyglotHash.Compute(pos), pos.Hash);
        pos.Validate();
    }

    [Fact]
    public void EnPassant_CapturingCheckingPawn_IsLegal()
    {
        // Black has just played e7-e5, checking the white king on f4 with the
        // pawn. f5xe6 en passant removes the checking pawn.
        Position pos = Fen.Parse("k7/8/8/4pP2/5K2/8/8/8 w - e6 0 1");

        Assert.True(HasEnPassantMove(pos, "f5", "e6"));
    }

    [Fact]
    public void EnPassant_ExposingRookCheck_IsIllegal()
    {
        // White king h5, black rook a5, black pawn d5. Capturing d5 en passant
        // vacates both d5 and e5, opening the rook's fifth-rank check.
        Position pos = Fen.Parse("k7/8/8/r2pP2K/8/8/8/8 w - d6 0 1");

        Assert.False(HasEnPassantMove(pos, "e5", "d6"));
    }

    [Fact]
    public void EnPassant_ExposingBishopCheck_IsIllegal()
    {
        // White king h7 is shielded from the b1 bishop by the f5 pawn.
        // f5xe6 leaves the b1-h7 diagonal, exposing the king.
        Position pos = Fen.Parse("k7/7K/8/4pP2/8/8/8/1b6 w - e6 0 1");

        Assert.False(HasEnPassantMove(pos, "f5", "e6"));
    }

    [Fact]
    public void EnPassant_BlockingSliderCheck_IsLegal()
    {
        // Synthetic position (not reachable from a legal game): the white king
        // is in check from the h3 bishop, and d5xe6 interposes on e6. The EP
        // move must still be generated because it resolves the check.
        Position pos = Fen.Parse("k1K5/8/8/3Pp3/8/7b/8/8 w - e6 0 1");

        Assert.True(HasEnPassantMove(pos, "d5", "e6"));
    }

    [Fact]
    public void EnPassant_WhenKingStaysInCheck_IsIllegal()
    {
        // White king e1 is checked by the b4 bishop; d5xe6 does not interpose
        // on the b4-e1 diagonal, so the king would remain in check.
        Position pos = Fen.Parse("k7/8/8/3Pp3/1b6/8/8/4K3 w - e6 0 1");

        Assert.False(HasAnyEnPassantMove(pos));
    }

    [Fact]
    public void Quiescence_Stalemate_ReturnsDraw()
    {
        Position pos = Fen.Parse("k7/8/KQ6/8/8/8/8/8 b - - 0 1");

        int score = Search.SearchPosition(pos, 0);

        Assert.Equal(0, score);
    }

    [Fact]
    public void Root_Checkmate_ReturnsNegativeMateScore()
    {
        Position pos = Fen.Parse("k7/1Q6/K7/8/8/8/8/8 b - - 0 1");

        var result = Search.Think(pos, SearchLimits.Depth(1));

        Assert.True(result.Score <= -Search.Mate, $"Expected mate score, got {result.Score}");
        Assert.Equal(default, result.BestMove);
    }

    [Fact]
    public void FiftyMoveRule_ReturnsDraw()
    {
        Position pos = Fen.Parse("4k3/8/8/8/8/8/4P3/4K3 w - - 100 1");

        int score = Search.SearchPosition(pos, 3);

        Assert.Equal(0, score);
    }

    [Fact]
    public void FiftyMoveRule_CheckmateTakesPrecedence()
    {
        Position pos = Fen.Parse("k7/1Q6/K7/8/8/8/8/8 b - - 100 1");

        int score = Search.SearchPosition(pos, 1);

        Assert.True(score <= -Search.Mate, $"Expected mate score, got {score}");
    }

    [Theory]
    [InlineData("4k3/8/8/8/8/8/8/4K3 w - - 0 1")]        // K vs K
    [InlineData("4k3/8/8/8/8/8/8/3BK3 w - - 0 1")]        // K+B vs K
    [InlineData("4k3/8/8/8/8/8/8/3NK3 w - - 0 1")]        // K+N vs K
    [InlineData("2b1k3/8/8/8/8/8/8/5BK1 w - - 0 1")]     // same-colour bishops
    public void InsufficientMaterial_ReturnsDraw(string fen)
    {
        Position pos = Fen.Parse(fen);

        int score = Search.SearchPosition(pos, 3);

        Assert.Equal(0, score);
    }

    [Fact]
    public void ThreefoldRepetition_InGameHistory_ReturnsDraw()
    {
        Position pos = Fen.Parse(Fen.Initial);
        var history = new List<ulong> { pos.Hash };

        // Two knight round-trips return to the initial position for the third time.
        string[] shuffle = { "g1f3", "g8f6", "f3g1", "f6g8", "g1f3", "g8f6", "f3g1", "f6g8" };
        foreach (string uci in shuffle)
        {
            Assert.True(Move.TryFromUci(uci, pos, out Move move));
            pos.MakeMove(move);
            history.Add(pos.Hash);
        }

        var result = Search.Think(pos, new SearchLimits
        {
            MaxDepth = 5,
            GameHistory = history,
        });

        Assert.Equal(0, result.Score);
        Assert.NotEqual(default, result.BestMove);
    }

    [Fact]
    public void SoftTimeLimit_StopsBeforeHardLimit()
    {
        var limits = new SearchLimits
        {
            MaxDepth = 64,
            SoftLimit = TimeSpan.FromMilliseconds(100),
            HardLimit = TimeSpan.FromSeconds(10),
        };

        var stopwatch = Stopwatch.StartNew();
        var result = Search.Think(Fen.Parse(Fen.Initial), limits);
        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(2),
            $"Search ignored the soft limit and ran for {stopwatch.Elapsed}");
        Assert.NotEqual(default, result.BestMove);
    }

    [Fact]
    public void MovetimeLimit_ActsAsHardDeadline()
    {
        var result = Search.Think(Fen.Parse(Fen.Initial), SearchLimits.Movetime(100));

        // Debug builds are much slower; the important thing is that a 100ms
        // movetime never runs for an unreasonable amount of time (i.e. the
        // hard deadline is enforced and the search does not run to depth 64).
        Assert.True(result.Elapsed < TimeSpan.FromSeconds(15),
            $"Search exceeded movetime: {result.Elapsed}");
        Assert.NotEqual(default, result.BestMove);
    }

    [Fact]
    public void NodeLimit_StopsSearchWithLegalMove()
    {
        var result = Search.Think(Fen.Parse(Fen.Initial), new SearchLimits
        {
            MaxDepth = 64,
            MaxNodes = 5_000,
            HardLimit = TimeSpan.FromSeconds(10),
        });

        Assert.True(result.Nodes <= 5_000 + 4_096,
            $"Node limit overshoot too large: {result.Nodes}");
        Assert.NotEqual(default, result.BestMove);
    }

    [Fact]
    public void Cancellation_ReturnsLegalMoveAndRestoresPosition()
    {
        Position pos = Fen.Parse(Fen.Initial);
        string before = Fen.Write(pos);
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(50);

        var result = Search.Think(pos, new SearchLimits
        {
            MaxDepth = 64,
            Token = cts.Token,
        });

        Assert.True(result.Elapsed < TimeSpan.FromSeconds(2));
        Assert.NotEqual(default, result.BestMove);
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Fact]
    public void TimeManager_Movetime_SetsHardDeadlineEqualToMovetime()
    {
        var limits = TimeManager.FromGo(movetimeMs: 250);

        Assert.Equal(TimeSpan.FromMilliseconds(250), limits.SoftLimit);
        Assert.Equal(TimeSpan.FromMilliseconds(250), limits.HardLimit);
    }

    [Fact]
    public void TimeManager_ClockBudget_RespectsOverhead()
    {
        var limits = TimeManager.FromGo(myTimeMs: 1_000, myIncMs: 0, movestogo: 10, overheadMs: 50);

        Assert.NotNull(limits.SoftLimit);
        Assert.NotNull(limits.HardLimit);
        Assert.True(limits.SoftLimit!.Value <= limits.HardLimit!.Value);
        Assert.True(limits.HardLimit.Value < TimeSpan.FromMilliseconds(1_000),
            $"Hard limit {limits.HardLimit} must leave room for move overhead");
    }

    [Fact]
    public void GoParameters_ParsesNodesMovetimeAndInfinite()
    {
        Assert.True(GoParameters.TryParse("go nodes 12345", out var nodes));
        Assert.Equal(12_345, nodes.Nodes);

        Assert.True(GoParameters.TryParse("go movetime 250", out var movetime));
        Assert.Equal(250, movetime.MovetimeMs);

        Assert.True(GoParameters.TryParse("go infinite", out var infinite));
        Assert.True(infinite.Infinite);
    }

    private static bool HasEnPassantMove(Position pos, string from, string to)
    {
        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);
        for (int i = 0; i < n; i++)
        {
            if (moves[i].Flag == MoveFlag.EnPassant &&
                moves[i].From == Square(from) && moves[i].To == Square(to))
                return true;
        }
        return false;
    }

    private static bool HasAnyEnPassantMove(Position pos)
    {
        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);
        for (int i = 0; i < n; i++)
        {
            if (moves[i].Flag == MoveFlag.EnPassant)
                return true;
        }
        return false;
    }

    private static int Square(string name) =>
        (name[1] - '1') * 8 + (name[0] - 'a');

    private static string SquareName(int square) =>
        $"{(char)('a' + (square & 7))}{(char)('1' + (square >> 3))}";
}

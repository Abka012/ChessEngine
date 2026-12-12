namespace ChessEngine.Tests;

/// <summary>
/// The search and the match adjudicator must agree on automatic draws.
/// </summary>
public class DrawAdjudicationTests
{
    [Fact]
    public void SameColorBishops_AreDrawForSearchAndAdjudicator()
    {
        const string fen = "7k/8/8/8/8/4B3/8/K1b5 w - - 0 1";
        Position pos = Fen.Parse(fen);
        var repetition = new Dictionary<ulong, int>();

        string? terminal = MatchAdjudicator.CheckTerminal(pos, repetition);
        var search = Search.Think(pos, SearchLimits.Depth(10));

        Assert.Equal("1/2-1/2", terminal);
        Assert.Equal("Draw", search.Status);
        Assert.Equal(0, search.CompletedDepth);
    }

    [Fact]
    public void OppositeColorBishops_AreNotAutomaticDraw()
    {
        const string fen = "7k/8/8/8/8/4B3/8/K4b2 w - - 0 1";
        Position pos = Fen.Parse(fen);
        var repetition = new Dictionary<ulong, int>();

        string? terminal = MatchAdjudicator.CheckTerminal(pos, repetition);

        Assert.Null(terminal);
        Assert.False(Search.IsInsufficientMaterial(pos));
    }

    [Fact]
    public void ThreefoldRepetition_IsDrawForBoth()
    {
        Position pos = Fen.Parse(Fen.Initial);
        pos.HalfmoveClock = 8;
        ulong key = PolyglotHash.Compute(pos);
        var repetition = new Dictionary<ulong, int> { [key] = 3 };

        string? terminal = MatchAdjudicator.CheckTerminal(pos, repetition);

        var limits = SearchLimits.Depth(10);
        limits.GameHistory = new[] { pos.Hash, pos.Hash, pos.Hash };
        var search = Search.Think(pos, limits);

        Assert.Equal("1/2-1/2", terminal);
        Assert.Equal("Draw", search.Status);
    }
}

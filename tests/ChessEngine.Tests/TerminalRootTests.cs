namespace ChessEngine.Tests;

/// <summary>
/// Regression tests for terminal and drawn search roots. These positions must
/// return immediately instead of iterating to <see cref="SearchLimits.MaxDepthDefault"/>.
/// </summary>
public class TerminalRootTests
{
    private const string CheckmateFen = "7k/6Q1/6K1/8/8/8/8/8 b - - 0 1";
    private const string StalemateFen = "7k/5Q2/6K1/8/8/8/8/8 b - - 0 1";
    private const string InsufficientMaterialFen = "8/8/8/8/8/8/8/K6k w - - 0 1";
    private const string HalfmoveDrawFen = "7k/8/8/8/8/8/8/K6R w - - 100 50";

    [Fact]
    public void CheckmateRoot_ReturnsImmediatelyWithoutIterating()
    {
        var completedDepths = new List<int>();

        var result = Search.Think(Fen.Parse(CheckmateFen), SearchLimits.Depth(20),
            r => completedDepths.Add(r.Depth));

        Assert.Equal("Checkmate", result.Status);
        Assert.Equal(0, result.CompletedDepth);
        Assert.Equal(0, result.Depth);
        Assert.Equal(-Search.Mate, result.Score);
        Assert.Equal(default, result.BestMove);
        Assert.Equal(new[] { 0 }, completedDepths);
        Assert.True(result.Elapsed < TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public void StalemateRoot_ReturnsImmediatelyWithoutIterating()
    {
        var completedDepths = new List<int>();

        var result = Search.Think(Fen.Parse(StalemateFen), SearchLimits.Depth(20),
            r => completedDepths.Add(r.Depth));

        Assert.Equal("Stalemate", result.Status);
        Assert.Equal(0, result.CompletedDepth);
        Assert.Equal(0, result.Score);
        Assert.Equal(default, result.BestMove);
        Assert.Equal(new[] { 0 }, completedDepths);
    }

    [Fact]
    public void InsufficientMaterialRoot_ReturnsDrawImmediately()
    {
        var completedDepths = new List<int>();

        var result = Search.Think(Fen.Parse(InsufficientMaterialFen), SearchLimits.Depth(20),
            r => completedDepths.Add(r.Depth));

        Assert.Equal("Draw", result.Status);
        Assert.Equal(0, result.CompletedDepth);
        Assert.Equal(0, result.Score);
        Assert.NotEqual(default, result.BestMove);
        Assert.Equal(new[] { 0 }, completedDepths);
    }

    [Fact]
    public void FiftyMoveRoot_ReturnsDrawImmediately()
    {
        var result = Search.Think(Fen.Parse(HalfmoveDrawFen), SearchLimits.Depth(20));

        Assert.Equal("Draw", result.Status);
        Assert.Equal(0, result.CompletedDepth);
        Assert.Equal(0, result.Score);
    }

    [Fact]
    public void ThreefoldRepetitionRoot_ReturnsDrawImmediately()
    {
        Position pos = Fen.Parse(Fen.Initial);
        pos.HalfmoveClock = 8;
        ulong key = PolyglotHash.Compute(pos);
        var limits = SearchLimits.Depth(20);
        limits.GameHistory = new[] { key, key, key };

        var result = Search.Think(pos, limits);

        Assert.Equal("Draw", result.Status);
        Assert.Equal(0, result.CompletedDepth);
        Assert.Equal(0, result.Score);
        Assert.NotEqual(default, result.BestMove);
    }

    [Fact]
    public void ForcedMate_StopsAtProvenMateDistance()
    {
        // Re1-e8 is mate in one. The search must not continue to depth 256 just
        // because every deeper iteration is cheap.
        const string mateInOne = "6k1/5ppp/8/8/8/8/5PPP/4R1K1 w - - 0 1";
        var completedDepths = new List<int>();

        var result = Search.Think(Fen.Parse(mateInOne), SearchLimits.Depth(256),
            r => completedDepths.Add(r.Depth));

        Assert.True(Search.IsMateScore(result.Score));
        Assert.Equal(1, result.CompletedDepth);
        Assert.Equal(new[] { 1 }, completedDepths);
        Assert.Equal("Completed", result.Status);
    }
}

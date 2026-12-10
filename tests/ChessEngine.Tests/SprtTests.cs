namespace ChessEngine.Tests;

public class SprtTests
{
    [Fact]
    public void ExpectedScore_MatchesEloConvention()
    {
        Assert.Equal(0.5, Sprt.ExpectedScore(0), 12);
        Assert.Equal(0.64, Sprt.ExpectedScore(100), 2);
        Assert.Equal(0.0, Sprt.EloFromScore(0.5), 9);
    }

    [Fact]
    public void Bounds_MatchAlphaAndBeta()
    {
        var settings = new SprtSettings { Alpha = 0.05, Beta = 0.05 };
        var result = Sprt.Evaluate(10, 10, 10, settings);

        Assert.Equal(Math.Log(0.95 / 0.05), result.UpperBound, 9);
        Assert.Equal(Math.Log(0.05 / 0.95), result.LowerBound, 9);
    }

    [Fact]
    public void DominantWins_AcceptAlternativeHypothesis()
    {
        var result = Sprt.Evaluate(300, 0, 0, new SprtSettings { Elo0 = 0, Elo1 = 5 });

        Assert.True(result.Finished);
        Assert.True(result.AcceptAlternative);
        Assert.True(result.Llr > result.UpperBound);
    }

    [Fact]
    public void DominantLosses_AcceptNullHypothesis()
    {
        var result = Sprt.Evaluate(0, 0, 300, new SprtSettings { Elo0 = 0, Elo1 = 5 });

        Assert.True(result.Finished);
        Assert.False(result.AcceptAlternative);
        Assert.True(result.Llr < result.LowerBound);
    }

    [Fact]
    public void EvenMatch_DoesNotStop()
    {
        var result = Sprt.Evaluate(50, 900, 50, new SprtSettings { Elo0 = 0, Elo1 = 5 });

        Assert.False(result.Finished);
        Assert.InRange(result.Llr, result.LowerBound, result.UpperBound);
    }
}

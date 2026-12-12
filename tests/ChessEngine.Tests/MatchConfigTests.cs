namespace ChessEngine.Tests;

/// <summary>
/// Tests for match configuration and search statistics aggregation.
/// </summary>
public class MatchConfigTests
{
    [Fact]
    public void FixedDepth_MatchConfig_HasCorrectDepth()
    {
        var config = new MatchConfig
        {
            Mode = MatchMode.FixedDepth,
            Depth = 8,
            Games = 4,
        };

        Assert.Equal(MatchMode.FixedDepth, config.Mode);
        Assert.Equal(8, config.Depth);
        Assert.Equal(4, config.Games);
    }

    [Fact]
    public void FixedTime_MatchConfig_HasCorrectMoveTime()
    {
        var config = new MatchConfig
        {
            Mode = MatchMode.MoveTime,
            MoveTimeMs = 500,
            Games = 2,
        };

        Assert.Equal(MatchMode.MoveTime, config.Mode);
        Assert.Equal(500, config.MoveTimeMs);
    }

    [Fact]
    public void Clock_MatchConfig_HasCorrectTimeControl()
    {
        var config = new MatchConfig
        {
            Mode = MatchMode.Clock,
            ClockBaseMs = 180_000,
            ClockIncrementMs = 1000,
            Games = 2,
        };

        Assert.Equal(MatchMode.Clock, config.Mode);
        Assert.Equal(180_000, config.ClockBaseMs);
        Assert.Equal(1000, config.ClockIncrementMs);
    }

    [Fact]
    public void MatchResult_AvgStats_InitializedToZero()
    {
        var result = new MatchResult
        {
            TotalGames = 0,
        };

        Assert.Equal(0, result.EngineAAvgDepth);
        Assert.Equal(0, result.EngineAAvgNodes);
        Assert.Equal(0, result.EngineBAvgDepth);
        Assert.Equal(0, result.EngineBAvgNodes);
    }

    [Fact]
    public void MatchResult_Estimate_NoGames_ReturnsZero()
    {
        var result = new MatchResult { TotalGames = 0 };
        Assert.Equal(0, result.EloEstimate);
    }

    [Fact]
    public void MatchResult_PerfectScore_EstimateIsLarge()
    {
        var result = new MatchResult
        {
            EngineAWins = 10,
            EngineBWins = 0,
            Draws = 0,
            TotalGames = 10,
        };

        Assert.True(result.EloEstimate > 0);
        Assert.True(result.EngineAPercent == 100);
    }

    [Fact]
    public void MatchResult_EloReliable_BelowMinimumGames()
    {
        var result = new MatchResult
        {
            EngineAWins = 0,
            EngineBWins = 2,
            Draws = 0,
            TotalGames = 2,
        };

        Assert.False(result.EloIsReliable);
        Assert.True(result.TotalGames < MatchResult.MinGamesForElo);
    }

    [Fact]
    public void MatchResult_EloReliable_AtMinimumGames()
    {
        var result = new MatchResult
        {
            EngineAWins = 5,
            EngineBWins = 5,
            Draws = 0,
            TotalGames = MatchResult.MinGamesForElo,
        };

        Assert.True(result.EloIsReliable);
        Assert.Equal(10, MatchResult.MinGamesForElo);
    }

    [Fact]
    public void MatchResult_EloReliable_NoGames()
    {
        var result = new MatchResult { TotalGames = 0 };
        Assert.False(result.EloIsReliable);
    }

    [Fact]
    public void MatchResult_ShutoutScores_HaveNoFiniteElo()
    {
        var loss = new MatchResult { EngineBWins = 10, TotalGames = 10 };
        var win = new MatchResult { EngineAWins = 10, TotalGames = 10 };
        var split = new MatchResult
        {
            EngineAWins = 5,
            EngineBWins = 5,
            TotalGames = 10,
        };

        Assert.False(loss.EloIsDefined);
        Assert.False(win.EloIsDefined);
        Assert.True(split.EloIsDefined);
    }

    [Fact]
    public void RequestedDepthFor_OnlyFixedDepthMatchesRecordATarget()
    {
        Assert.Equal(0, MatchRunner.RequestedDepthFor(MatchMode.Clock, 5, 64));
        Assert.Equal(0, MatchRunner.RequestedDepthFor(MatchMode.MoveTime, 5, 64));
        Assert.Equal(6, MatchRunner.RequestedDepthFor(MatchMode.FixedDepth, 6, 6));
        Assert.Equal(6, MatchRunner.RequestedDepthFor(MatchMode.FixedDepth, 6, 0));
    }
}

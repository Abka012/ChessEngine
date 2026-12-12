namespace ChessEngine.Tests;

/// <summary>
/// Tests for configurable clock-time allocation.
/// </summary>
public class TimeManagerTests
{
    public static IEnumerable<object[]> TimeControls => new[]
    {
        // base ms, increment ms, expected soft ms, expected hard ms
        new object[] { 60_000, 0, 1_200.0, 1_920.0 },       // 1+0
        new object[] { 180_000, 2_000, 5_100.0, 8_160.0 },   // 3+2
        new object[] { 300_000, 0, 6_000.0, 9_600.0 },       // 5+0
        new object[] { 600_000, 5_000, 15_750.0, 25_200.0 }, // 10+5
        new object[] { 900_000, 10_000, 25_500.0, 40_800.0 },// 15+10
    };

    [Theory]
    [MemberData(nameof(TimeControls))]
    public void DefaultAllocation_UsesFiftyMoveHorizonAndConfiguredOverhead(
        int baseMs, int incrementMs, double expectedSoftMs, double expectedHardMs)
    {
        var limits = TimeManager.FromGo(
            myTimeMs: baseMs,
            myIncMs: incrementMs,
            overheadMs: 10);

        Assert.NotNull(limits.SoftLimit);
        Assert.NotNull(limits.HardLimit);
        Assert.Equal(expectedSoftMs, limits.SoftLimit!.Value.TotalMilliseconds, 3);
        Assert.Equal(expectedHardMs, limits.HardLimit!.Value.TotalMilliseconds, 3);
        Assert.True(limits.HardLimit <= TimeSpan.FromMilliseconds(baseMs - 10));
    }

    [Fact]
    public void HorizonMoves_IsConfigurable()
    {
        var options = new TimeManagementOptions { HorizonMoves = 100 };

        var limits = TimeManager.FromGo(myTimeMs: 60_000, overheadMs: 10, options: options);

        Assert.Equal(600, limits.SoftLimit!.Value.TotalMilliseconds, 3);
        Assert.Equal(960, limits.HardLimit!.Value.TotalMilliseconds, 3);
    }

    [Fact]
    public void ExplicitMovestogo_OverridesConfiguredHorizon()
    {
        var options = new TimeManagementOptions { HorizonMoves = 50 };

        var limits = TimeManager.FromGo(
            myTimeMs: 1_000, movestogo: 10, overheadMs: 10, options: options);

        // The 5% fraction cap applies after the movestogo base allocation.
        Assert.Equal(50, limits.SoftLimit!.Value.TotalMilliseconds, 3);
        Assert.Equal(80, limits.HardLimit!.Value.TotalMilliseconds, 3);
    }

    [Fact]
    public void MaxTimeFraction_CapsAllocation()
    {
        var options = new TimeManagementOptions
        {
            HorizonMoves = 10,
            MaxTimeFraction = 0.01,
            MinThinkMs = 0,
        };

        var limits = TimeManager.FromGo(myTimeMs: 1_000, overheadMs: 10, options: options);

        Assert.Equal(10, limits.SoftLimit!.Value.TotalMilliseconds, 3);
        Assert.Equal(16, limits.HardLimit!.Value.TotalMilliseconds, 3);
    }

    [Fact]
    public void IncrementFraction_IsConfigurable()
    {
        var noIncrement = new TimeManagementOptions
        {
            IncrementFraction = 0,
            MaxTimeFraction = 1.0,
        };
        var fullIncrement = new TimeManagementOptions
        {
            IncrementFraction = 1.0,
            MaxTimeFraction = 1.0,
        };

        var without = TimeManager.FromGo(myTimeMs: 60_000, myIncMs: 2_000, overheadMs: 10, options: noIncrement);
        var with = TimeManager.FromGo(myTimeMs: 60_000, myIncMs: 2_000, overheadMs: 10, options: fullIncrement);

        Assert.Equal(1_200, without.SoftLimit!.Value.TotalMilliseconds, 3);
        Assert.Equal(3_200, with.SoftLimit!.Value.TotalMilliseconds, 3);
    }

    [Fact]
    public void MinThinkTime_IsConfigurableAndClampedToSafeTime()
    {
        var options = new TimeManagementOptions
        {
            HorizonMoves = 1_000,
            MinThinkMs = 25,
        };

        var limits = TimeManager.FromGo(myTimeMs: 1_000, overheadMs: 10, options: options);
        Assert.Equal(25, limits.SoftLimit!.Value.TotalMilliseconds, 3);

        options.MinThinkMs = 5_000;
        var clamped = TimeManager.FromGo(myTimeMs: 100, overheadMs: 10, options: options);
        Assert.Equal(90, clamped.SoftLimit!.Value.TotalMilliseconds, 3);
        Assert.Equal(90, clamped.HardLimit!.Value.TotalMilliseconds, 3);
    }

    [Fact]
    public void HardMultiplier_IsConfigurable()
    {
        var options = new TimeManagementOptions { HardMultiplier = 1.0 };

        var limits = TimeManager.FromGo(myTimeMs: 60_000, overheadMs: 10, options: options);

        Assert.Equal(limits.SoftLimit, limits.HardLimit);
    }

    [Fact]
    public void TinyClock_NeverAllocatesMoreThanRemainingTimeMinusOverhead()
    {
        var limits = TimeManager.FromGo(myTimeMs: 20, overheadMs: 10);

        Assert.NotNull(limits.SoftLimit);
        Assert.NotNull(limits.HardLimit);
        Assert.True(limits.SoftLimit!.Value <= TimeSpan.FromMilliseconds(10));
        Assert.True(limits.HardLimit!.Value <= TimeSpan.FromMilliseconds(10));
        Assert.True(limits.SoftLimit <= limits.HardLimit);
    }

    [Fact]
    public void ClockBelowOverhead_AllocatesAtLeastOneMillisecond()
    {
        var limits = TimeManager.FromGo(myTimeMs: 5, overheadMs: 10);

        Assert.Equal(TimeSpan.FromMilliseconds(1), limits.SoftLimit);
        Assert.Equal(TimeSpan.FromMilliseconds(1), limits.HardLimit);
    }

    [Fact]
    public void DepthOnly_DoesNotApplyATimeLimit()
    {
        var limits = TimeManager.FromGo(depth: 5);

        Assert.Null(limits.SoftLimit);
        Assert.Null(limits.HardLimit);
        Assert.Equal(5, limits.MaxDepth);
    }

    [Fact]
    public void ZeroClock_DoesNotCreateAnUnlimitedSearch()
    {
        var limits = TimeManager.FromGo(myTimeMs: 0);

        Assert.Equal(TimeSpan.FromMilliseconds(1), limits.SoftLimit);
        Assert.Equal(TimeSpan.FromMilliseconds(1), limits.HardLimit);
    }

    [Fact]
    public void Movetime_RemainsAHardDeadlineRegardlessOfOptions()
    {
        var options = new TimeManagementOptions { MaxTimeFraction = 0.5 };

        var limits = TimeManager.FromGo(movetimeMs: 250, options: options);

        Assert.Equal(TimeSpan.FromMilliseconds(250), limits.SoftLimit);
        Assert.Equal(TimeSpan.FromMilliseconds(250), limits.HardLimit);
    }
}

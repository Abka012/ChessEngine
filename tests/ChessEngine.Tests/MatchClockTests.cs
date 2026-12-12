namespace ChessEngine.Tests;

/// <summary>
/// Tests for the match-side clock bookkeeping. UCI clock fields are always
/// color-based (White first), never side-to-move-based.
/// </summary>
public class MatchClockTests
{
    [Fact]
    public void GoFields_WhiteToMove_MapsWhiteClockToWtime()
    {
        var clock = new MatchClock(whiteMs: 12_345, blackMs: 6_789,
            whiteIncrementMs: 100, blackIncrementMs: 200);

        var fields = clock.GoFields();

        Assert.Equal(12_345, fields.Wtime);
        Assert.Equal(6_789, fields.Btime);
        Assert.Equal(100, fields.Winc);
        Assert.Equal(200, fields.Binc);
    }

    [Fact]
    public void GoFields_BlackToMove_DoesNotSwapClockFields()
    {
        // Black's clock is much larger here: a side-to-move-based mapping
        // would incorrectly put it in wtime.
        var clock = new MatchClock(whiteMs: 500, blackMs: 60_000,
            whiteIncrementMs: 0, blackIncrementMs: 5_000);

        var fields = clock.GoFields();

        Assert.Equal(500, fields.Wtime);
        Assert.Equal(60_000, fields.Btime);
        Assert.Equal(0, fields.Winc);
        Assert.Equal(5_000, fields.Binc);
    }

    [Fact]
    public void ApplyMove_SubtractsElapsedTime()
    {
        var clock = new MatchClock(1_000, 1_000, 0, 0);

        bool flagged = clock.ApplyMove(whiteToMove: true, elapsedMs: 250, out int remaining);

        Assert.False(flagged);
        Assert.Equal(750, remaining);
        Assert.Equal(750, clock.WhiteMs);
        Assert.Equal(1_000, clock.BlackMs);
    }

    [Fact]
    public void ApplyMove_AddsIncrementAfterMove()
    {
        var clock = new MatchClock(1_000, 1_000, whiteIncrementMs: 500, blackIncrementMs: 300);

        bool flagged = clock.ApplyMove(whiteToMove: true, elapsedMs: 250, out int remaining);

        Assert.False(flagged);
        Assert.Equal(1_250, remaining);
        Assert.Equal(1_250, clock.WhiteMs);
    }

    [Fact]
    public void ApplyMove_BlackUsesBlackIncrement()
    {
        var clock = new MatchClock(1_000, 2_000, whiteIncrementMs: 500, blackIncrementMs: 300);

        bool flagged = clock.ApplyMove(whiteToMove: false, elapsedMs: 200, out int remaining);

        Assert.False(flagged);
        Assert.Equal(2_100, remaining);
        Assert.Equal(1_000, clock.WhiteMs);
        Assert.Equal(2_100, clock.BlackMs);
    }

    [Fact]
    public void ApplyMove_ExceedingClockFlagsEvenWithIncrement()
    {
        var clock = new MatchClock(1_000, 1_000, whiteIncrementMs: 5_000, blackIncrementMs: 5_000);

        bool flagged = clock.ApplyMove(whiteToMove: true, elapsedMs: 1_001, out int remaining);

        Assert.True(flagged);
        Assert.Equal(0, remaining);
        Assert.Equal(0, clock.WhiteMs);
    }

    [Fact]
    public void ApplyMove_ExactRemainingTimeFlags()
    {
        var clock = new MatchClock(1_000, 1_000, 0, 0);

        bool flagged = clock.ApplyMove(whiteToMove: false, elapsedMs: 1_000, out int remaining);

        Assert.True(flagged);
        Assert.Equal(0, remaining);
        Assert.Equal(0, clock.BlackMs);
    }

    [Fact]
    public void ApplyMove_FlaggedMoveDoesNotReceiveIncrement()
    {
        var clock = new MatchClock(100, 100, 10_000, 10_000);

        clock.ApplyMove(whiteToMove: true, elapsedMs: 101, out _);

        // The clock stays at zero; the increment must not rescue the flag.
        Assert.Equal(0, clock.WhiteMs);
    }

    [Fact]
    public void Constructor_ClampsNegativeValues()
    {
        var clock = new MatchClock(-10, -20, -30, -40);

        Assert.Equal(0, clock.WhiteMs);
        Assert.Equal(0, clock.BlackMs);
        Assert.Equal(0, clock.WhiteIncrementMs);
        Assert.Equal(0, clock.BlackIncrementMs);
    }
}

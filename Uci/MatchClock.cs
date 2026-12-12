/// <summary>
/// UCI clock fields for a <c>go</c> command. The fields are always ordered
/// White first, Black second, regardless of which side is to move.
/// </summary>
internal readonly record struct GoClockFields(int Wtime, int Btime, int Winc, int Binc);

/// <summary>
/// Match-side clock bookkeeping. This is deliberately independent of the
/// engine's own time manager: it tracks the real clocks used for adjudication
/// and for the values sent in <c>go wtime/btime/winc/binc</c>.
/// </summary>
internal sealed class MatchClock
{
    public int WhiteMs { get; private set; }
    public int BlackMs { get; private set; }
    public int WhiteIncrementMs { get; }
    public int BlackIncrementMs { get; }

    public MatchClock(int whiteMs, int blackMs, int whiteIncrementMs, int blackIncrementMs)
    {
        WhiteMs = Math.Max(0, whiteMs);
        BlackMs = Math.Max(0, blackMs);
        WhiteIncrementMs = Math.Max(0, whiteIncrementMs);
        BlackIncrementMs = Math.Max(0, blackIncrementMs);
    }

    public MatchClock(int baseMs, int incrementMs)
        : this(baseMs, baseMs, incrementMs, incrementMs)
    {
    }

    public int Remaining(bool whiteToMove) => whiteToMove ? WhiteMs : BlackMs;

    /// <summary>
    /// UCI fields are always White's clock in <c>wtime</c> and Black's clock in
    /// <c>btime</c>. The side to move must not change that mapping. Keeping the
    /// method parameterless makes a side-to-move-based swap impossible.
    /// </summary>
    public GoClockFields GoFields() =>
        new(WhiteMs, BlackMs, WhiteIncrementMs, BlackIncrementMs);

    /// <summary>
    /// Deduct elapsed wall time from the moving side. Returns true when the
    /// move was made after the clock expired. The increment is added only after
    /// an in-time move; it never rescues an overspend.
    /// </summary>
    public bool ApplyMove(bool whiteToMove, double elapsedMs, out int remainingMs)
    {
        int before = Remaining(whiteToMove);
        if (before <= 0 || elapsedMs >= before)
        {
            SetRemaining(whiteToMove, 0);
            remainingMs = 0;
            return true;
        }

        double after = before - Math.Max(0, elapsedMs);
        int increment = whiteToMove ? WhiteIncrementMs : BlackIncrementMs;
        long updated = (long)Math.Ceiling(after) + increment;
        updated = Math.Max(1, Math.Min(int.MaxValue, updated));

        SetRemaining(whiteToMove, (int)updated);
        remainingMs = (int)updated;
        return false;
    }

    private void SetRemaining(bool whiteToMove, int value)
    {
        if (whiteToMove)
            WhiteMs = value;
        else
            BlackMs = value;
    }
}

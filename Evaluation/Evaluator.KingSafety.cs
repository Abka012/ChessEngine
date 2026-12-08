using System.Numerics;

/// <summary>
/// King safety evaluation: shield pawns around the own king.
/// </summary>
public static partial class Evaluator
{
    private const int ShieldPawnMg = 10;

    /// <summary>
    /// Add king safety score (shield pawns around the king) for both sides.
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddKingSafety(Position pos, ref int mg, ref int eg)
    {
        mg += KingShieldScore(pos, white: true) - KingShieldScore(pos, white: false);
    }

    /// <summary>
    /// Compute king shield score for one side: number of own pawns on the three
    /// squares directly in front of the castled king.
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Shield score (higher = safer king).</returns>
    internal static int KingShieldScore(Position pos, bool white)
    {
        ulong kingBitboard = pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)];
        if (kingBitboard == 0)
            return 0;

        int kingSq = BitOperations.TrailingZeroCount(kingBitboard);
        int rank = kingSq >> 3;

        ulong forward = white ? RanksAbove(rank) : RanksBelow(rank);
        ulong shield = Attacks.King[kingSq] & forward;
        ulong ownPawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];

        return BitOperations.PopCount(shield & ownPawns) * ShieldPawnMg;
    }
}

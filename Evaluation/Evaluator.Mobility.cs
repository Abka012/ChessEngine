using System.Numerics;

/// <summary>
/// Mobility evaluation: number of legal squares each piece can move to,
/// with a bonus for forward (toward enemy) mobility.
/// </summary>
public static partial class Evaluator
{
    private static readonly int[] MobilityMg = { 4, 3, 2, 1 }; // N, B, R, Q
    private static readonly int[] MobilityEg = { 4, 3, 2, 1 };

    /// <summary>
    /// Add mobility score for both sides (knights, bishops, rooks, queens).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddMobility(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = MobilityFor(pos, white: true);
        (int blackMg, int blackEg) = MobilityFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

    /// <summary>
    /// Compute mobility score for one side (knights, bishops, rooks, queens).
    /// Forward mobility (on the enemy half) is weighted higher.
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Middlegame and endgame mobility scores.</returns>
    internal static (int Mg, int Eg) MobilityFor(Position pos, bool white)
    {
        ulong own = white ? pos.WhiteOccupied : pos.BlackOccupied;
        ulong occ = pos.AllOccupied;
        int mg = 0;
        int eg = 0;

        ulong knights = pos.Pieces[(int)(white ? Piece.WhiteKnight : Piece.BlackKnight)];
        while (knights != 0)
        {
            int sq = BitOperations.TrailingZeroCount(knights);
            knights &= knights - 1;
            AddMobilityPiece(ref mg, ref eg, kind: 0, Attacks.Knight[sq] & ~own, sq, white);
        }

        ulong bishops = pos.Pieces[(int)(white ? Piece.WhiteBishop : Piece.BlackBishop)];
        while (bishops != 0)
        {
            int sq = BitOperations.TrailingZeroCount(bishops);
            bishops &= bishops - 1;
            AddMobilityPiece(ref mg, ref eg, kind: 1, Magic.BishopAttacks(sq, occ) & ~own, sq, white);
        }

        ulong rooks = pos.Pieces[(int)(white ? Piece.WhiteRook : Piece.BlackRook)];
        while (rooks != 0)
        {
            int sq = BitOperations.TrailingZeroCount(rooks);
            rooks &= rooks - 1;
            AddMobilityPiece(ref mg, ref eg, kind: 2, Magic.RookAttacks(sq, occ) & ~own, sq, white);
        }

        ulong queens = pos.Pieces[(int)(white ? Piece.WhiteQueen : Piece.BlackQueen)];
        while (queens != 0)
        {
            int sq = BitOperations.TrailingZeroCount(queens);
            queens &= queens - 1;
            AddMobilityPiece(ref mg, ref eg, kind: 3, Magic.QueenAttacks(sq, occ) & ~own, sq, white);
        }

        return (mg, eg);
    }

    private static void AddMobilityPiece(ref int mg, ref int eg, int kind, ulong moves, int sq, bool white)
    {
        int count = BitOperations.PopCount(moves);

        // Weight forward mobility (toward enemy side) higher than backward mobility.
        int sqRank = sq >> 3;
        bool forward = white ? sqRank >= 4 : sqRank <= 3;
        int forwardBonus = forward ? 2 : 0;

        mg += (MobilityMg[kind] + forwardBonus) * count;
        eg += (MobilityEg[kind] + forwardBonus) * count;
    }
}

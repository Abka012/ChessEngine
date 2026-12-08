using System.Numerics;

public static partial class Evaluator
{
    private static readonly int[] MobilityMg = { 4, 3, 2, 1 }; // N, B, R, Q
    private static readonly int[] MobilityEg = { 4, 3, 2, 1 };

    internal static void AddMobility(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = MobilityFor(pos, white: true);
        (int blackMg, int blackEg) = MobilityFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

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

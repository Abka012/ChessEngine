using System.Numerics;

public static partial class Evaluator
{
    private const int ShieldPawnMg = 10;

    internal static void AddKingSafety(Position pos, ref int mg, ref int eg)
    {
        mg += KingShieldScore(pos, white: true) - KingShieldScore(pos, white: false);
    }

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

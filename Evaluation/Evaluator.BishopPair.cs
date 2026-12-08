using System.Numerics;

public static partial class Evaluator
{
    private const int BishopPairMg = 30;
    private const int BishopPairEg = 50;

    internal static void AddBishopPair(Position pos, ref int mg, ref int eg)
    {
        if (BitOperations.PopCount(pos.Pieces[(int)Piece.WhiteBishop]) >= 2)
        {
            mg += BishopPairMg;
            eg += BishopPairEg;
        }

        if (BitOperations.PopCount(pos.Pieces[(int)Piece.BlackBishop]) >= 2)
        {
            mg -= BishopPairMg;
            eg -= BishopPairEg;
        }
    }
}

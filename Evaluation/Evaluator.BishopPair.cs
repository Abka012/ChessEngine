using System.Numerics;

/// <summary>
/// Bishop pair evaluation: bonus for having both bishops of a color.
/// </summary>
public static partial class Evaluator
{
    private const int BishopPairMg = 30;
    private const int BishopPairEg = 50;

    /// <summary>
    /// Add bishop pair bonus for both sides (+30 mg / +50 eg for having both bishops).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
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

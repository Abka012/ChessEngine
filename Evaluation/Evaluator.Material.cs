using System.Numerics;

/// <summary>
/// Material values and piece-square tables (PST) for the tapered evaluation.
/// Includes both middlegame and endgame values for each piece type.
/// </summary>
public static partial class Evaluator
{
    private static readonly int[] MgValues = { 100, 320, 330, 500, 900, 0 };
    private static readonly int[] EgValues = { 120, 300, 320, 550, 950, 0 };

    /// <summary>
    /// Add material and piece-square table scores for all pieces on the board.
    /// Scores are accumulated from White's perspective (positive = White ahead).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    private static void AddMaterialAndPst(Position pos, ref int mg, ref int eg)
    {
        for (int p = 0; p < 12; p++)
        {
            int kind = p % 6;
            ulong bb = pos.Pieces[p];

            while (bb != 0)
            {
                int sq = BitOperations.TrailingZeroCount(bb);
                bb &= bb - 1;

                // Tables are written from White's perspective, a1-first.
                int tableSq = p < 6 ? sq : sq ^ 56;

                int mgValue = MgValues[kind] + MgPst[kind][tableSq];
                int egValue = EgValues[kind] + EgPst[kind][tableSq];

                if (p < 6)
                {
                    mg += mgValue;
                    eg += egValue;
                }
                else
                {
                    mg -= mgValue;
                    eg -= egValue;
                }
            }
        }
    }

    private static readonly int[] PawnMgPst =
    {
          0,  0,  0,  0,  0,  0,  0,  0,
          5, 10, 10,-20,-20, 10, 10,  5,
          5, -5,-10,  0,  0,-10, -5,  5,
          0,  0,  0, 20, 20,  0,  0,  0,
          5,  5, 10, 25, 25, 10,  5,  5,
         10, 10, 20, 30, 30, 20, 10, 10,
         50, 50, 50, 50, 50, 50, 50, 50,
          0,  0,  0,  0,  0,  0,  0,  0,
    };

    private static readonly int[] PawnEgPst =
    {
          0,  0,  0,  0,  0,  0,  0,  0,
         10, 10, 10, 10, 10, 10, 10, 10,
         10, 10, 10, 10, 10, 10, 10, 10,
         15, 15, 15, 15, 15, 15, 15, 15,
         25, 25, 25, 25, 25, 25, 25, 25,
         40, 40, 40, 40, 40, 40, 40, 40,
         60, 60, 60, 60, 60, 60, 60, 60,
          0,  0,  0,  0,  0,  0,  0,  0,
    };

    private static readonly int[] KnightPst =
    {
        -50,-40,-30,-30,-30,-30,-40,-50,
        -40,-20,  0,  5,  5,  0,-20,-40,
        -30,  5, 10, 15, 15, 10,  5,-30,
        -30,  0, 15, 20, 20, 15,  0,-30,
        -30,  5, 15, 20, 20, 15,  5,-30,
        -30,  0, 10, 15, 15, 10,  0,-30,
        -40,-20,  0,  0,  0,  0,-20,-40,
        -50,-40,-30,-30,-30,-30,-40,-50,
    };

    private static readonly int[] BishopPst =
    {
        -20,-10,-10,-10,-10,-10,-10,-20,
        -10,  5,  0,  0,  0,  0,  5,-10,
        -10, 10, 10, 10, 10, 10, 10,-10,
        -10,  0, 10, 10, 10, 10,  0,-10,
        -10,  5,  5, 10, 10,  5,  5,-10,
        -10,  0,  5, 10, 10,  5,  0,-10,
        -10,  0,  0,  0,  0,  0,  0,-10,
        -20,-10,-10,-10,-10,-10,-10,-20,
    };

    private static readonly int[] RookPst =
    {
          0,  0,  0,  5,  5,  0,  0,  0,
         -5,  0,  0,  0,  0,  0,  0, -5,
         -5,  0,  0,  0,  0,  0,  0, -5,
         -5,  0,  0,  0,  0,  0,  0, -5,
         -5,  0,  0,  0,  0,  0,  0, -5,
         -5,  0,  0,  0,  0,  0,  0, -5,
          5, 10, 10, 10, 10, 10, 10,  5,
          0,  0,  0,  0,  0,  0,  0,  0,
    };

    private static readonly int[] QueenPst =
    {
        -20,-10,-10, -5, -5,-10,-10,-20,
        -10,  0,  5,  0,  0,  0,  0,-10,
        -10,  5,  5,  5,  5,  5,  0,-10,
          0,  0,  5,  5,  5,  5,  0, -5,
         -5,  0,  5,  5,  5,  5,  0, -5,
        -10,  0,  5,  5,  5,  5,  0,-10,
        -10,  0,  0,  0,  0,  0,  0,-10,
        -20,-10,-10, -5, -5,-10,-10,-20,
    };

    private static readonly int[] KingMgPst =
    {
         20, 30, 10,  0,  0, 10, 30, 20,
         20, 20,  0,  0,  0,  0, 20, 20,
        -10,-20,-20,-20,-20,-20,-20,-10,
        -20,-30,-30,-40,-40,-30,-30,-20,
        -30,-40,-40,-50,-50,-40,-40,-30,
        -30,-40,-40,-50,-50,-40,-40,-30,
        -30,-40,-40,-50,-50,-40,-40,-30,
        -30,-40,-40,-50,-50,-40,-40,-30,
    };

    private static readonly int[] KingEgPst =
    {
        -50,-30,-30,-30,-30,-30,-30,-50,
        -30,-30,  0,  0,  0,  0,-30,-30,
        -30,-10, 20, 30, 30, 20,-10,-30,
        -30,-10, 30, 40, 40, 30,-10,-30,
        -30,-10, 30, 40, 40, 30,-10,-30,
        -30,-10, 20, 30, 30, 20,-10,-30,
        -30,-20,-10,  0,  0,-10,-20,-30,
        -50,-40,-30,-20,-20,-30,-40,-50,
    };

    private static readonly int[][] MgPst =
    {
        PawnMgPst, KnightPst, BishopPst, RookPst, QueenPst, KingMgPst,
    };

    private static readonly int[][] EgPst =
    {
        PawnEgPst, KnightPst, BishopPst, RookPst, QueenPst, KingEgPst,
    };
}

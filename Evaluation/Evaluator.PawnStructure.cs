using System.Numerics;

/// <summary>
/// Pawn structure evaluation: doubled pawns, isolated pawns, and passed pawns.
/// </summary>
public static partial class Evaluator
{
    private const int DoubledMg = -10;
    private const int DoubledEg = -15;
    private const int IsolatedMg = -15;
    private const int IsolatedEg = -20;

    private static readonly int[] PassedMg = { 0, 2, 5, 10, 17, 30, 50, 75 };
    private static readonly int[] PassedEg = { 0, 5, 10, 20, 35, 60, 100, 150 };

    internal static void AddPawnStructure(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = PawnStructureFor(pos, white: true);
        (int blackMg, int blackEg) = PawnStructureFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

    /// <summary>
    /// Evaluate pawn structure for one side: doubled, isolated, and passed pawns.
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Middlegame and endgame scores for the given side.</returns>
    internal static (int Mg, int Eg) PawnStructureFor(Position pos, bool white)
    {
        ulong pawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];
        ulong enemyPawns = pos.Pieces[(int)(white ? Piece.BlackPawn : Piece.WhitePawn)];
        int mg = 0;
        int eg = 0;

        for (int file = 0; file < 8; file++)
        {
            ulong fileMask = FileMask(file);
            int count = BitOperations.PopCount(pawns & fileMask);

            if (count == 0)
                continue;

            if (count > 1)
            {
                mg += DoubledMg * (count - 1);
                eg += DoubledEg * (count - 1);
            }

            ulong adjacentFiles = 0;
            if (file > 0) adjacentFiles |= FileMask(file - 1);
            if (file < 7) adjacentFiles |= FileMask(file + 1);

            if ((pawns & adjacentFiles) == 0)
            {
                mg += IsolatedMg * count;
                eg += IsolatedEg * count;
            }
        }

        ulong bb = pawns;
        while (bb != 0)
        {
            int sq = BitOperations.TrailingZeroCount(bb);
            bb &= bb - 1;

            int rank = sq >> 3;
            int file = sq & 7;

            ulong files = FileMask(file);
            if (file > 0) files |= FileMask(file - 1);
            if (file < 7) files |= FileMask(file + 1);

            ulong ahead = white ? RanksAbove(rank) : RanksBelow(rank);

            if ((enemyPawns & files & ahead) == 0)
            {
                int passedRank = white ? rank : 7 - rank;
                mg += PassedMg[passedRank];
                eg += PassedEg[passedRank];
            }
        }

        return (mg, eg);
    }
}

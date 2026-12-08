using System.Numerics;

/// <summary>
/// Rook placement evaluation: open files, semi-open files, and seventh rank.
/// </summary>
public static partial class Evaluator
{
    private const int OpenFileMg = 20;
    private const int OpenFileEg = 10;
    private const int SemiOpenFileMg = 10;
    private const int SemiOpenFileEg = 5;
    private const int SeventhRankMg = 20;
    private const int SeventhRankEg = 20;

    /// <summary>
    /// Add rook placement score for both sides (open files, semi-open files, seventh rank).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddRookPlacement(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = RookPlacementFor(pos, white: true);
        (int blackMg, int blackEg) = RookPlacementFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

    /// <summary>
    /// Compute rook placement score for one side (open/semi-open files, seventh rank).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Middlegame and endgame rook placement scores.</returns>
    internal static (int Mg, int Eg) RookPlacementFor(Position pos, bool white)
    {
        ulong rooks = pos.Pieces[(int)(white ? Piece.WhiteRook : Piece.BlackRook)];
        ulong ownPawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];
        ulong enemyPawns = pos.Pieces[(int)(white ? Piece.BlackPawn : Piece.WhitePawn)];
        int mg = 0;
        int eg = 0;

        while (rooks != 0)
        {
            int sq = BitOperations.TrailingZeroCount(rooks);
            rooks &= rooks - 1;

            int file = sq & 7;
            int rank = sq >> 3;
            ulong fileMask = FileMask(file);

            bool hasOwnPawn = (ownPawns & fileMask) != 0;
            bool hasAnyPawn = ((ownPawns | enemyPawns) & fileMask) != 0;

            if (!hasAnyPawn)
            {
                mg += OpenFileMg;
                eg += OpenFileEg;
            }
            else if (!hasOwnPawn)
            {
                mg += SemiOpenFileMg;
                eg += SemiOpenFileEg;
            }

            if (white ? rank == 6 : rank == 1)
            {
                mg += SeventhRankMg;
                eg += SeventhRankEg;
            }
        }

        return (mg, eg);
    }
}

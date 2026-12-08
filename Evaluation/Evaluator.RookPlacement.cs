using System.Numerics;

public static partial class Evaluator
{
    private const int OpenFileMg = 20;
    private const int OpenFileEg = 10;
    private const int SemiOpenFileMg = 10;
    private const int SemiOpenFileEg = 5;
    private const int SeventhRankMg = 20;
    private const int SeventhRankEg = 20;

    internal static void AddRookPlacement(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = RookPlacementFor(pos, white: true);
        (int blackMg, int blackEg) = RookPlacementFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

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

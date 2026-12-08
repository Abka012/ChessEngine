using System.Numerics;

public static partial class Evaluator
{
    // ========================================================================
    // Outposts — knights on squares protected by own pawns and safe from enemy
    // pawns are strong, especially near the enemy king
    // ========================================================================

    private const int OutpostMg = 20;
    private const int OutpostEg = 30;
    private const int OutpostAdvancedMg = 10;
    private const int OutpostAdvancedEg = 15;

    /// <summary>
    /// Add outpost score for both sides (knights on pawn-protected, enemy-pawn-safe squares,
    /// with extra bonus for advanced outposts near the enemy king).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddOutposts(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = OutpostsFor(pos, white: true);
        (int blackMg, int blackEg) = OutpostsFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

    /// <summary>
    /// Compute outpost score for one side (knights on outpost squares).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Middlegame and endgame outpost scores.</returns>
    internal static (int Mg, int Eg) OutpostsFor(Position pos, bool white)
    {
        ulong ownPawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];
        ulong enemyPawns = pos.Pieces[(int)(white ? Piece.BlackPawn : Piece.WhitePawn)];
        ulong ownKnights = pos.Pieces[(int)(white ? Piece.WhiteKnight : Piece.BlackKnight)];
        ulong enemyKingBB = pos.Pieces[(int)(white ? Piece.BlackKing : Piece.WhiteKing)];
        int enemyKingSq = enemyKingBB == 0 ? -1 : BitOperations.TrailingZeroCount(enemyKingBB);

        int mg = 0;
        int eg = 0;

        ulong bb = ownKnights;
        while (bb != 0)
        {
            int sq = BitOperations.TrailingZeroCount(bb);
            bb &= bb - 1;

            int sqFile = sq & 7;
            int sqRank = sq >> 3;

            // Is the knight protected by at least one own pawn?
            bool pawnProtected = PawnAttacksSquare(ownPawns, white, sq);
            if (!pawnProtected) continue;

            // Is the square NOT attackable by any enemy pawn?
            bool enemyPawnAttacks = PawnAttacksSquare(enemyPawns, !white, sq);
            if (enemyPawnAttacks) continue;

            // Outpost found.
            mg += OutpostMg;
            eg += OutpostEg;

            // Extra bonus for advanced outposts (ranks 4-7 for white, 3-0 for black).
            bool advanced = white ? sqRank >= 4 : sqRank <= 3;
            if (advanced)
            {
                mg += OutpostAdvancedMg;
                eg += OutpostAdvancedEg;

                // Even stronger bonus if the outpost is near the enemy king.
                if (enemyKingSq >= 0)
                {
                    int kingFile = enemyKingSq & 7;
                    int kingRank = enemyKingSq >> 3;
                    int fileDist = Math.Abs(sqFile - kingFile);
                    int rankDist = Math.Abs(sqRank - kingRank);
                    int dist = fileDist + rankDist;
                    if (dist <= 2)
                    {
                        mg += OutpostMg / 2;
                        eg += OutpostEg / 2;
                    }
                }
            }
        }

        return (mg, eg);
    }
}

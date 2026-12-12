using System.Numerics;

/// <summary>
/// King attack / initiative evaluation: zone control around the enemy king,
/// castling bonus, pawn storm, and open file bonuses/penalties.
/// </summary>
public static partial class Evaluator
{
    // ========================================================================
    // King Attack — initiative and attack on the enemy king
    // ========================================================================

    private const int KingZoneAttackMg = 8;
    private const int KingZoneAttackEg = 4;
    private const int CastledKingMg = 15;
    private const int CastledKingEg = 5;
    private const int PawnStormMg = 10;
    private const int PawnStormEg = 5;
    private const int EnemyKingOpenFileMg = 25;
    private const int EnemyKingOpenFileEg = 15;
    private const int OwnKingOpenFileMg = -30;
    private const int OwnKingOpenFileEg = -40;

    /// <summary>
    /// Add king attack score for both sides (zone control, castling bonus, pawn storm, open file).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddKingAttack(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = KingAttackFor(pos, white: true);
        (int blackMg, int blackEg) = KingAttackFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

    /// <summary>
    /// Compute king attack score for one side (zone control around enemy king,
    /// castling bonus, pawn storm, open file bonuses/penalties).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Middlegame and endgame king attack scores.</returns>
    internal static (int Mg, int Eg) KingAttackFor(Position pos, bool white)
    {
        int us = white ? 0 : 1;
        int them = 1 - us;

        // Kings.
        ulong ownKingBB = pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)];
        ulong enemyKingBB = pos.Pieces[(int)(white ? Piece.BlackKing : Piece.WhiteKing)];
        if (ownKingBB == 0 || enemyKingBB == 0)
            return (0, 0);

        int ownKingSq = BitOperations.TrailingZeroCount(ownKingBB);
        int enemyKingSq = BitOperations.TrailingZeroCount(enemyKingBB);
        int ownKingFile = ownKingSq & 7;
        int enemyKingFile = enemyKingSq & 7;
        int ownKingRank = ownKingSq >> 3;
        int enemyKingRank = enemyKingSq >> 3;

        int mg = 0;
        int eg = 0;
        int phase = ComputePhase(pos);

        // --- Castling bonus: own king castled in the middlegame ---
        bool ownKingCastled = (white && ownKingSq is 6 or 2) || (!white && ownKingSq is 62 or 58);
        if (ownKingCastled && phase > 12)
        {
            mg += CastledKingMg;
            eg += CastledKingEg;
        }

        // --- King zone control: bonus for pieces attacking squares around enemy king ---
        for (int df = -1; df <= 1; df++)
        {
            int f = enemyKingFile + df;
            if (f < 0 || f > 7) continue;

            for (int dr = -1; dr <= 1; dr++)
            {
                int r = enemyKingRank + dr;
                if (r < 0 || r > 7) continue;

                int zoneSq = r * 8 + f;
                if (zoneSq == enemyKingSq) continue; // don't count the king's own square

                bool attacked = Attacks.IsAttackedBy(pos, zoneSq, us);
                if (attacked)
                {
                    mg += KingZoneAttackMg;
                    eg += KingZoneAttackEg;
                }
            }
        }

        // --- Pawn storm: bonus for own pawns advanced on the enemy king's side ---
        ulong ownPawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];
        bool kingKingside = enemyKingFile >= 4;
        int pawnsOnKingSide = 0;

        ulong bb = ownPawns;
        while (bb != 0)
        {
            int sq = BitOperations.TrailingZeroCount(bb);
            bb &= bb - 1;

            int file = sq & 7;
            int rank = sq >> 3;

            // Is this pawn on the same side as the enemy king?
            bool sameSide = kingKingside ? file >= 4 : file <= 3;
            if (!sameSide) continue;

            // Is it advanced (past its starting rank)?
            bool advanced = white ? rank >= 3 : rank <= 4;
            if (!advanced) continue;

            pawnsOnKingSide++;
        }

        // Bonus scales with number of advanced pawns on the king's side.
        if (pawnsOnKingSide > 0)
        {
            int count = Math.Min(pawnsOnKingSide, 3);
            mg += PawnStormMg * count;
            eg += PawnStormEg * count;
        }

        // --- King in open file ---
        // Enemy king on open file (no pawns) + own heavy pieces on that file
        // → bonus (we can attack along the file).
        ulong enemyKingFileMask = FileMask(enemyKingFile);
        ulong allPawns = pos.Pieces[(int)Piece.WhitePawn] | pos.Pieces[(int)Piece.BlackPawn];
        ulong occupied = pos.AllOccupied;
        bool enemyKingFileOpen = (allPawns & enemyKingFileMask) == 0;
        if (enemyKingFileOpen)
        {
            ulong ownHeavy = white
                ? (pos.Pieces[(int)Piece.WhiteRook] | pos.Pieces[(int)Piece.WhiteQueen])
                : (pos.Pieces[(int)Piece.BlackRook] | pos.Pieces[(int)Piece.BlackQueen]);
            int heavyCount = BitOperations.PopCount(ownHeavy & enemyKingFileMask);
            if (heavyCount > 0)
            {
                mg += EnemyKingOpenFileMg * Math.Min(heavyCount, 2);
                eg += EnemyKingOpenFileEg * Math.Min(heavyCount, 2);
            }
        }

        // Own king on open file (no pawns) + enemy heavy pieces on that file
        // → penalty (we are exposed). Heavy pieces elsewhere do not create
        // pressure on this file, so they must not trigger the penalty.
        ulong ownKingFileMask = FileMask(ownKingFile);
        bool ownKingFileOpen = (allPawns & ownKingFileMask) == 0;
        if (ownKingFileOpen)
        {
            ulong enemyHeavy = white
                ? (pos.Pieces[(int)Piece.BlackRook] | pos.Pieces[(int)Piece.BlackQueen])
                : (pos.Pieces[(int)Piece.WhiteRook] | pos.Pieces[(int)Piece.WhiteQueen]);
            int heavyCount = BitOperations.PopCount(enemyHeavy & ownKingFileMask);
            if (heavyCount > 0)
            {
                mg += OwnKingOpenFileMg * Math.Min(heavyCount, 2);
                eg += OwnKingOpenFileEg * Math.Min(heavyCount, 2);
            }
        }

        return (mg, eg);
    }
}

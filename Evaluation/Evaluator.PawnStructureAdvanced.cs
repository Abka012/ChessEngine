using System.Numerics;

/// <summary>
/// Advanced pawn structure evaluation: king shield, holes near the king, and backward pawns.
/// </summary>
public static partial class Evaluator
{
    // ========================================================================
    // King Shield — pawns in front of the castled king
    // ========================================================================

    private const int ShieldMissingMg = -20;
    private const int ShieldMissingEg = -25;
    private const int ShieldAdvancedMg = -8;
    private const int ShieldAdvancedEg = -12;
    private const int KingInOpenMg = -40;
    private const int KingInOpenEg = -60;

    /// <summary>
    /// Add king shield score for both sides (missing shield pawns, advanced shield pawns,
    /// uncastled king in the open).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddKingShield(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = KingShieldFor(pos, white: true);
        (int blackMg, int blackEg) = KingShieldFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

    /// <summary>
    /// Compute king shield score for one side.
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Middlegame and endgame shield scores.</returns>
    internal static (int Mg, int Eg) KingShieldFor(Position pos, bool white)
    {
        ulong kingBB = pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)];
        if (kingBB == 0)
            return (0, 0);

        int kingSq = BitOperations.TrailingZeroCount(kingBB);
        int kingFile = kingSq & 7;
        int kingRank = kingSq >> 3;
        int direction = white ? 1 : -1;
        int homeRank = white ? 0 : 7;

        // The shield is the pawn rank directly in front of the king, evaluated
        // on the king's file and its two neighbours.
        int shieldRank = kingRank + direction;
        if (shieldRank < 0 || shieldRank > 7)
            return (0, 0);

        bool kingCastled = (white && kingSq is 6 or 2) || (!white && kingSq is 62 or 58);

        int mg = 0;
        int eg = 0;
        bool hasShieldPawn = false;

        ulong ownPawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];

        for (int f = Math.Max(0, kingFile - 1); f <= Math.Min(7, kingFile + 1); f++)
        {
            if ((ownPawns & (1UL << (shieldRank * 8 + f))) != 0)
            {
                hasShieldPawn = true;
                continue;
            }

            // A pawn one rank further forward still shields the king, but less
            // effectively because it leaves a hole behind it.
            int advancedRank = shieldRank + direction;
            if (advancedRank >= 0 && advancedRank <= 7 &&
                (ownPawns & (1UL << (advancedRank * 8 + f))) != 0)
            {
                mg += ShieldAdvancedMg;
                eg += ShieldAdvancedEg;
            }
            else if (kingCastled)
            {
                mg += ShieldMissingMg;
                eg += ShieldMissingEg;
            }
        }

        // A king that has left its home rank without any pawn cover is exposed.
        if (!hasShieldPawn && kingRank != homeRank)
        {
            mg += KingInOpenMg;
            eg += KingInOpenEg;
        }

        return (mg, eg);
    }

    // ========================================================================
    // Holes — squares near the king not controlled by any own pawn
    // ========================================================================

    private const int HoleMg = -15;
    private const int HoleEg = -20;

    /// <summary>
    /// Add hole score for both sides (squares near the king not controlled by any own pawn).
    /// Holes only matter while non-pawn pieces remain to occupy them, so the
    /// term fades out with game phase.
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddHoles(Position pos, ref int mg, ref int eg)
    {
        int phase = ComputePhase(pos);
        if (phase == 0)
            return;

        (int whiteMg, int whiteEg) = HolesFor(pos, white: true);
        (int blackMg, int blackEg) = HolesFor(pos, white: false);

        int holesMg = whiteMg - blackMg;
        int holesEg = whiteEg - blackEg;
        mg += holesMg * phase / MaxPhase;
        eg += holesEg * phase / MaxPhase;
    }

    /// <summary>
    /// Compute hole score for one side (squares near the king not controlled by any own pawn).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Middlegame and endgame hole scores.</returns>
    internal static (int Mg, int Eg) HolesFor(Position pos, bool white)
    {
        ulong kingBB = pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)];
        if (kingBB == 0)
            return (0, 0);

        int kingSq = BitOperations.TrailingZeroCount(kingBB);
        int kingFile = kingSq & 7;
        int kingRank = kingSq >> 3;

        ulong ownPawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];
        ulong occupied = pos.AllOccupied;

        // Pawn attack table: squares that a pawn on `sq` attacks.
        // For finding holes, we invert: which pawns attack square `target`?
        // A white pawn on `defenderSq` attacks `target` if target is one rank ahead
        // and one file left/right.
        int mg = 0;
        int eg = 0;

        // Check a 5x5 zone around the king (clamped to board).
        for (int df = -2; df <= 2; df++)
        {
            int f = kingFile + df;
            if (f < 0 || f > 7) continue;

            for (int dr = -2; dr <= 2; dr++)
            {
                int r = kingRank + dr;
                if (r < 0 || r > 7) continue;

                // Only consider squares on the player's side of the board.
                if (white && r > 3) continue;   // white's side: ranks 0-3
                if (!white && r < 4) continue;  // black's side: ranks 4-7

                int targetSq = r * 8 + f;

                // A hole is an empty square. Counting squares occupied by a
                // piece (including the king itself) as holes inflated the score
                // for the side facing the enemy king.
                if ((occupied & (1UL << targetSq)) != 0)
                    continue;

                // Is the target attacked by any own pawn?
                bool pawnControls = PawnAttacksSquare(ownPawns, white, targetSq);

                if (!pawnControls)
                {
                    mg += HoleMg;
                    eg += HoleEg;
                }
            }
        }

        return (mg, eg);
    }

    private static bool PawnAttacksSquare(ulong ownPawns, bool white, int targetSq)
    {
        int targetFile = targetSq & 7;
        int targetRank = targetSq >> 3;

        // Squares from which a pawn attacks targetSq:
        // White pawn attacks from one rank BEHIND, one file LEFT or RIGHT.
        int defenderRank = white ? targetRank - 1 : targetRank + 1;
        if (defenderRank < 0 || defenderRank > 7) return false;

        int[] defenderFiles = { targetFile - 1, targetFile + 1 };
        foreach (int df in defenderFiles)
        {
            if (df < 0 || df > 7) continue;
            int defenderSq = defenderRank * 8 + df;
            if ((ownPawns & (1UL << defenderSq)) != 0) return true;
        }

        return false;
    }

    // ========================================================================
    // Backward pawns — pawns that cannot advance safely and are not defended
    // ========================================================================

    private const int BackwardMg = -10;
    private const int BackwardEg = -15;

    /// <summary>
    /// Add backward pawn score for both sides (pawns that cannot advance safely and are not defended).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddBackwardPawns(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = BackwardPawnsFor(pos, white: true);
        (int blackMg, int blackEg) = BackwardPawnsFor(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

    /// <summary>
    /// Compute backward pawn score for one side.
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="white">True for white, false for black.</param>
    /// <returns>Middlegame and endgame backward pawn scores.</returns>
    internal static (int Mg, int Eg) BackwardPawnsFor(Position pos, bool white)
    {
        ulong ownPawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];
        ulong enemyPawns = pos.Pieces[(int)(white ? Piece.BlackPawn : Piece.WhitePawn)];

        int mg = 0;
        int eg = 0;

        ulong bb = ownPawns;
        while (bb != 0)
        {
            int sq = BitOperations.TrailingZeroCount(bb);
            bb &= bb - 1;

            int file = sq & 7;
            int rank = sq >> 3;

            // Only pawns on their own half can be backward.
            if (white && rank > 3) continue;
            if (!white && rank < 4) continue;

            // Is there a friendly pawn on an adjacent file on the same or higher rank?
            bool hasFriendlyPawnAhead = false;
            for (int df = -1; df <= 1; df += 2)
            {
                int f = file + df;
                if (f < 0 || f > 7) continue;

                // Check all ranks from this pawn's rank up to the promotion rank.
                int r = rank;
                int rEnd = white ? 6 : 1;
                int rStep = white ? 1 : -1;
                while (white ? r <= rEnd : r >= rEnd)
                {
                    int adjSq = r * 8 + f;
                    if ((ownPawns & (1UL << adjSq)) != 0)
                    {
                        hasFriendlyPawnAhead = true;
                        break;
                    }
                    r += rStep;
                }
                if (hasFriendlyPawnAhead) break;
            }
            if (hasFriendlyPawnAhead) continue;

            // Is this square attacked by an enemy pawn (can be captured)?
            bool enemyAttacks = PawnAttacksSquare(enemyPawns, !white, sq);
            if (!enemyAttacks) continue;

            // Can any friendly pawn defend this square?
            bool friendlyDefends = PawnAttacksSquare(ownPawns, white, sq);
            if (friendlyDefends) continue;

            // Backward pawn found.
            mg += BackwardMg;
            eg += BackwardEg;
        }

        return (mg, eg);
    }
}

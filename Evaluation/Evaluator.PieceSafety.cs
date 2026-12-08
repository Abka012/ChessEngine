using System.Numerics;

public static partial class Evaluator
{
    /// <summary>
    /// Penalizes pieces that are attacked by enemy pieces worth more than their defenders
    /// ("hanging" or inadequately defended pieces).
    ///
    /// This reduces blunders at shallow depth because the evaluation immediately reflects
    /// that a piece can be won, so the search prefers moving it even when it cannot see
    /// the full capture sequence.
    ///
    /// Scoring rules (per non-king piece):
    ///   - Attacked and completely undefended:   -full piece value  (hanging)
    ///   - Attacked, defended, but the cheapest attacker is worth more than the best defender:
    ///                                           -(LVA - MVD), capped at piece value
    ///   - Not attacked, or adequately defended: 0
    /// </summary>
    /// <summary>
    /// Add piece safety score for both sides. Penalizes pieces that are attacked
    /// by enemy pieces worth more than their defenders ("hanging" pieces).
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <param name="mg">Middlegame score accumulator.</param>
    /// <param name="eg">Endgame score accumulator.</param>
    internal static void AddPieceSafety(Position pos, ref int mg, ref int eg)
    {
        (int whiteMg, int whiteEg) = PieceSafetyScore(pos, white: true);
        (int blackMg, int blackEg) = PieceSafetyScore(pos, white: false);

        mg += whiteMg - blackMg;
        eg += whiteEg - blackEg;
    }

    internal static (int Mg, int Eg) PieceSafetyScore(Position pos, bool white)
    {
        int us = white ? 0 : 1;
        int them = 1 - us;

        ulong ownPawns = pos.Pieces[(int)(white ? Piece.WhitePawn : Piece.BlackPawn)];
        ulong ownKnights = pos.Pieces[(int)(white ? Piece.WhiteKnight : Piece.BlackKnight)];
        ulong ownBishops = pos.Pieces[(int)(white ? Piece.WhiteBishop : Piece.BlackBishop)];
        ulong ownRooks = pos.Pieces[(int)(white ? Piece.WhiteRook : Piece.BlackRook)];
        ulong ownQueens = pos.Pieces[(int)(white ? Piece.WhiteQueen : Piece.BlackQueen)];
        ulong ownKing = pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)];

        ulong enemyPawns = pos.Pieces[(int)(white ? Piece.BlackPawn : Piece.WhitePawn)];
        ulong enemyKnights = pos.Pieces[(int)(white ? Piece.BlackKnight : Piece.WhiteKnight)];
        ulong enemyBishops = pos.Pieces[(int)(white ? Piece.BlackBishop : Piece.WhiteBishop)];
        ulong enemyRooks = pos.Pieces[(int)(white ? Piece.BlackRook : Piece.WhiteRook)];
        ulong enemyQueens = pos.Pieces[(int)(white ? Piece.BlackQueen : Piece.WhiteQueen)];
        ulong enemyKing = pos.Pieces[(int)(white ? Piece.BlackKing : Piece.WhiteKing)];

        ulong occ = pos.AllOccupied;
        ulong enemyBQ = enemyBishops | enemyQueens;
        ulong enemyRQ = enemyRooks | enemyQueens;
        ulong ownBQ = ownBishops | ownQueens;
        ulong ownRQ = ownRooks | ownQueens;

        int mg = 0;
        int eg = 0;

        EvaluatePieceType(pos, ref mg, ref eg,
            ownPawns, kind: 0, mgValue: MgValues[0], egValue: EgValues[0],
            enemyPawns, enemyKnights, enemyBishops, enemyRooks, enemyQueens, enemyKing,
            occ, enemyBQ, enemyRQ, ownBQ, ownRQ,
            ownPawns, ownKnights, ownBishops, ownRooks, ownQueens, ownKing,
            us, them);

        EvaluatePieceType(pos, ref mg, ref eg,
            ownKnights, kind: 1, mgValue: MgValues[1], egValue: EgValues[1],
            enemyPawns, enemyKnights, enemyBishops, enemyRooks, enemyQueens, enemyKing,
            occ, enemyBQ, enemyRQ, ownBQ, ownRQ,
            ownPawns, ownKnights, ownBishops, ownRooks, ownQueens, ownKing,
            us, them);

        EvaluatePieceType(pos, ref mg, ref eg,
            ownBishops, kind: 2, mgValue: MgValues[2], egValue: EgValues[2],
            enemyPawns, enemyKnights, enemyBishops, enemyRooks, enemyQueens, enemyKing,
            occ, enemyBQ, enemyRQ, ownBQ, ownRQ,
            ownPawns, ownKnights, ownBishops, ownRooks, ownQueens, ownKing,
            us, them);

        EvaluatePieceType(pos, ref mg, ref eg,
            ownRooks, kind: 3, mgValue: MgValues[3], egValue: EgValues[3],
            enemyPawns, enemyKnights, enemyBishops, enemyRooks, enemyQueens, enemyKing,
            occ, enemyBQ, enemyRQ, ownBQ, ownRQ,
            ownPawns, ownKnights, ownBishops, ownRooks, ownQueens, ownKing,
            us, them);

        EvaluatePieceType(pos, ref mg, ref eg,
            ownQueens, kind: 4, mgValue: MgValues[4], egValue: EgValues[4],
            enemyPawns, enemyKnights, enemyBishops, enemyRooks, enemyQueens, enemyKing,
            occ, enemyBQ, enemyRQ, ownBQ, ownRQ,
            ownPawns, ownKnights, ownBishops, ownRooks, ownQueens, ownKing,
            us, them);

        return (mg, eg);
    }

    private static void EvaluatePieceType(
        Position pos, ref int mg, ref int eg,
        ulong ownPieces, int kind, int mgValue, int egValue,
        ulong enemyPawns, ulong enemyKnights, ulong enemyBishops, ulong enemyRooks,
        ulong enemyQueens, ulong enemyKing,
        ulong occ, ulong enemyBQ, ulong enemyRQ, ulong ownBQ, ulong ownRQ,
        ulong ownPawns, ulong ownKnights, ulong ownBishops, ulong ownRooks,
        ulong ownQueens, ulong ownKing,
        int us, int them)
    {
        ulong bb = ownPieces;
        while (bb != 0)
        {
            int sq = BitOperations.TrailingZeroCount(bb);
            bb &= bb - 1;

            // --- Enemy attackers of sq ---
            // Enemy pawns attacking sq: squares our pawn on sq would attack, occupied by enemy pawns.
            // (Pawn attacks are "reflected": the squares a white pawn attacks from sq are the
            //  squares from which a black pawn would attack sq.)
            ulong attackers = 0;
            attackers |= Attacks.Pawn[us, sq] & enemyPawns;
            attackers |= Attacks.Knight[sq] & enemyKnights;
            attackers |= Magic.BishopAttacks(sq, occ) & enemyBQ;
            attackers |= Magic.RookAttacks(sq, occ) & enemyRQ;
            attackers |= Attacks.King[sq] & enemyKing;

            if (attackers == 0)
                continue; // Not attacked — safe.

            // --- Our defenders of sq ---
            // Our pawns defending sq: squares an enemy pawn on sq would attack, occupied by our pawns.
            ulong defenders = 0;
            defenders |= Attacks.Pawn[them, sq] & ownPawns;
            defenders |= Attacks.Knight[sq] & ownKnights;
            defenders |= Magic.BishopAttacks(sq, occ) & ownBQ;
            defenders |= Magic.RookAttacks(sq, occ) & ownRQ;
            defenders |= Attacks.King[sq] & ownKing;
            defenders &= ~(1UL << sq); // never count the piece itself

            // --- Least valuable attacker (LVA) ---
            int lva = 9999;
            ulong att = attackers;
            while (att != 0)
            {
                int asq = BitOperations.TrailingZeroCount(att);
                att &= att - 1;
                int aKind = (int)pos.Squares[asq] % 6;
                int aValue = aKind switch
                {
                    0 => 100, // pawn
                    1 => 320, // knight
                    2 => 330, // bishop
                    3 => 500, // rook
                    _ => 900, // queen
                };
                if (aValue < lva) lva = aValue;
            }

            // --- Most valuable defender (MVD) ---
            int mvd = 0;
            ulong def = defenders;
            while (def != 0)
            {
                int dsq = BitOperations.TrailingZeroCount(def);
                def &= def - 1;
                int dKind = (int)pos.Squares[dsq] % 6;
                int dValue = dKind switch
                {
                    0 => 100, // pawn
                    1 => 320, // knight
                    2 => 330, // bishop
                    3 => 500, // rook
                    _ => 900, // queen
                };
                if (dValue > mvd) mvd = dValue;
            }

            // --- Penalty ---
            if (mvd == 0)
            {
                // Completely undefended — hanging piece.
                mg -= mgValue;
                eg -= egValue;
            }
            else if (lva > mvd)
            {
                // Inadequately defended — cheapest attacker worth more than best defender.
                int difference = lva - mvd;
                mg -= Math.Min(difference, mgValue);
                eg -= Math.Min(difference, egValue);
            }
        }
    }
}

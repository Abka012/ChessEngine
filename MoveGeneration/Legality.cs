using System.Numerics;

public static class Legality
{
    public static ulong ComputeKingDanger(Position pos, int kingSq, int enemyColor)
    {
        ulong occWithoutKing = pos.AllOccupied ^ (1UL << kingSq);

        ulong danger = 0;

        // Pawns
        ulong epawns = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhitePawn : Piece.BlackPawn)];
        while (epawns != 0)
        {
            int sq = BitOperations.TrailingZeroCount(epawns);
            danger |= Attacks.Pawn[enemyColor, sq];
            epawns &= epawns - 1;
        }

        // Knights
        ulong knights = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteKnight : Piece.BlackKnight)];
        while (knights != 0)
        {
            int sq = BitOperations.TrailingZeroCount(knights);
            danger |= Attacks.Knight[sq];
            knights &= knights - 1;
        }

        // Bishops + queens (diagonal)
        ulong bq = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteBishop : Piece.BlackBishop)]
                 | pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        while (bq != 0)
        {
            int sq = BitOperations.TrailingZeroCount(bq);
            danger |= Magic.BishopAttacks(sq, occWithoutKing);
            bq &= bq - 1;
        }

        // Rooks + queens (orthogonal)
        ulong rq = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteRook : Piece.BlackRook)]
                 | pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        while (rq != 0)
        {
            int sq = BitOperations.TrailingZeroCount(rq);
            danger |= Magic.RookAttacks(sq, occWithoutKing);
            rq &= rq - 1;
        }

        // Enemy king
        int eksq = BitOperations.TrailingZeroCount(
            pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteKing : Piece.BlackKing)]);
        if (eksq < 64)
            danger |= Attacks.King[eksq];

        return danger;
    }

    public static ulong ComputeCheckers(Position pos, int kingSq, int enemyColor)
    {
        ulong occ = pos.AllOccupied;

        ulong attackerPawns = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhitePawn : Piece.BlackPawn)];
        ulong attackerKnights = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteKnight : Piece.BlackKnight)];
        ulong attackerBQ = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteBishop : Piece.BlackBishop)]
                              | pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        ulong attackerRQ = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteRook : Piece.BlackRook)]
                              | pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];

        return (Attacks.Pawn[1 - enemyColor, kingSq] & attackerPawns)
              | (Attacks.Knight[kingSq] & attackerKnights)
              | (Magic.BishopAttacks(kingSq, occ) & attackerBQ)
              | (Magic.RookAttacks(kingSq, occ) & attackerRQ);
    }

    public static void ComputePins(Position pos, int kingSq, int enemyColor,
                                   out ulong pinned, Span<ulong> pinLines)
    {
        for (int i = 0; i < 64; i++) pinLines[i] = ulong.MaxValue;
        pinned = 0;

        ulong us = pos.WhiteToMove ? pos.WhiteOccupied : pos.BlackOccupied;
        ulong occ = pos.AllOccupied;

        ulong enemyRQ = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteRook : Piece.BlackRook)]
                      | pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        ulong enemyBQ = pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteBishop : Piece.BlackBishop)]
                      | pos.Pieces[(int)(enemyColor == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];

        pinned |= ScanPinners(kingSq, us, occ, enemyRQ, isBishop: false, pinLines);
        pinned |= ScanPinners(kingSq, us, occ, enemyBQ, isBishop: true, pinLines);
    }

    static ulong ScanPinners(int kingSq, ulong us, ulong occ, ulong enemySliders,
                             bool isBishop, Span<ulong> pinLines)
    {
        ulong directAttacks = isBishop
            ? Magic.BishopAttacks(kingSq, occ)
            : Magic.RookAttacks(kingSq, occ);

        ulong blockers = directAttacks & us;         // our blockers on the slider's rays
        ulong throughOccupancy = occ ^ blockers;     // remove them

        ulong xrayAttacks = isBishop
            ? Magic.BishopAttacks(kingSq, throughOccupancy)
            : Magic.RookAttacks(kingSq, throughOccupancy);

        ulong xrayPinners = xrayAttacks & enemySliders & ~directAttacks;

        ulong pinned = 0;
        while (xrayPinners != 0)
        {
            int pinnerSq = BitOperations.TrailingZeroCount(xrayPinners);
            ulong between = SquaresBetween[kingSq, pinnerSq];
            ulong ourBlocker = between & us;
            // X-rays were constructed so exactly one of our pieces sits between king & pinner.
            if (ourBlocker != 0 && BitOperations.PopCount(ourBlocker) == 1)
            {
                int pinnedSq = BitOperations.TrailingZeroCount(ourBlocker);
                pinned |= ourBlocker;
                pinLines[pinnedSq] = between | (1UL << pinnerSq);
            }
            xrayPinners &= xrayPinners - 1;
        }
        return pinned;
    }
    public static readonly ulong[,] SquaresBetween = BuildSquaresBetween();

    static ulong[,] BuildSquaresBetween()
    {
        var tbl = new ulong[64, 64];
        for (int a = 0; a < 64; a++)
            for (int b = 0; b < 64; b++)
            {
                if (a == b) continue;
                int ra = a >> 3, fa = a & 7;
                int rb = b >> 3, fb = b & 7;
                int dr = System.Math.Sign(rb - ra);
                int df = System.Math.Sign(fb - fa);
                bool aligned = ra == rb || fa == fb
                            || System.Math.Abs(ra - rb) == System.Math.Abs(fa - fb);
                if (!aligned) continue;

                ulong bb = 0;
                int r = ra + dr, f = fa + df;
                while (r != rb || f != fb)
                {
                    bb |= 1UL << (r * 8 + f);
                    r += dr; f += df;
                }
                tbl[a, b] = bb;
            }
        return tbl;
    }

    /// <summary>
    /// Whether <paramref name="sq"/> is attacked by any piece of
    /// <paramref name="byColor"/> under the given occupancy.
    /// </summary>
    public static bool IsSquareAttacked(Position pos, int sq, int byColor, ulong occ)
    {
        ulong pawns = pos.Pieces[(int)(byColor == 0 ? Piece.WhitePawn : Piece.BlackPawn)];
        return IsSquareAttacked(pos, sq, byColor, occ, pawns);
    }

    /// <summary>
    /// Overload used by en-passant legality where the captured pawn has already
    /// been removed from the pawn bitboard.
    /// </summary>
    public static bool IsSquareAttacked(Position pos, int sq, int byColor, ulong occ, ulong pawns)
    {
        ulong knights = pos.Pieces[(int)(byColor == 0 ? Piece.WhiteKnight : Piece.BlackKnight)];
        ulong bishops = pos.Pieces[(int)(byColor == 0 ? Piece.WhiteBishop : Piece.BlackBishop)];
        ulong rooks = pos.Pieces[(int)(byColor == 0 ? Piece.WhiteRook : Piece.BlackRook)];
        ulong queens = pos.Pieces[(int)(byColor == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        ulong king = pos.Pieces[(int)(byColor == 0 ? Piece.WhiteKing : Piece.BlackKing)];

        return (Attacks.Pawn[1 - byColor, sq] & pawns) != 0
            || (Attacks.Knight[sq] & knights) != 0
            || (Attacks.King[sq] & king) != 0
            || (Magic.BishopAttacks(sq, occ) & (bishops | queens)) != 0
            || (Magic.RookAttacks(sq, occ) & (rooks | queens)) != 0;
    }

    public static bool IsInCheck(Position pos)
    {
        bool white = pos.WhiteToMove;
        int kingSq = BitOperations.TrailingZeroCount(
            pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)]);
        int enemyColor = white ? 1 : 0;

        return IsSquareAttacked(pos, kingSq, enemyColor, pos.AllOccupied);
    }
}    
    
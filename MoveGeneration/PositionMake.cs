using System.Numerics;

public sealed partial class Position
{
    public void MakeMove(Move move)
    {
        int from = move.From;
        int to   = move.To;
        Piece moving = Squares[from];

        bool whiteMoving = WhiteToMove;     // the side doing the move

        Piece captured = move.IsEnPassant
            ? (whiteMoving ? Piece.BlackPawn : Piece.WhitePawn)
            : Squares[to];

        // 1. Save irreversible state
        _undoStack[_undoTop++] = new UndoInfo
        {
            Castling      = Castling,
            EpSquare      = EpSquare,
            HalfmoveClock = HalfmoveClock,
            Captured      = captured,
        };

        // 2. Update castling rights based on from/to squares
        Castling &= CastlingRightsMask[from] & CastlingRightsMask[to];

        // 3. Halfmove clock
        if (moving == Piece.WhitePawn || moving == Piece.BlackPawn || move.IsCapture)
            HalfmoveClock = 0;
        else
            HalfmoveClock++;

        // 4. Move the piece
        ulong fromTo = (1UL << from) | (1UL << to);
        Pieces[(int)moving] ^= fromTo;
        Squares[from] = Piece.None;
        Squares[to]   = moving;

        // 5. Capture (default case — special-cased below for ep / promo-capture)
        if (move.IsCapture && !move.IsEnPassant)
        {
            Pieces[(int)captured] ^= 1UL << to;
            // Squares[to] is already overwritten with the moving piece.
        }

        ApplySpecialMoves(move, to, captured, whiteMoving);

        // 6. EP square — set on double push only
        EpSquare = move.Flag == MoveFlag.DoublePawnPush
            ? (whiteMoving ? to - 8 : to + 8)
            : -1;

        // 7. Side / fullmove — the flip is the last thing we touch
        if (!whiteMoving) FullmoveNumber++;
        WhiteToMove = !whiteMoving;

        RebuildOccupancy();
    }

    void RebuildOccupancy()
    {
        ulong w = 0, b = 0;
        for (int p = (int)Piece.WhitePawn; p <= (int)Piece.WhiteKing; p++) w |= Pieces[p];
        for (int p = (int)Piece.BlackPawn; p <= (int)Piece.BlackKing; p++) b |= Pieces[p];
        WhiteOccupied = w;
        BlackOccupied = b;
        AllOccupied = w | b;
    }

    public void UnmakeMove(Move move)
    {
        int from = move.From;
        int to = move.To;

        // Flip side back first — symmetric to make's "flip last".
        WhiteToMove = !WhiteToMove;
        if (!WhiteToMove) FullmoveNumber--;
        bool whiteMoving = WhiteToMove;

        UndoInfo u = _undoStack[--_undoTop];
        Castling = u.Castling;
        EpSquare = u.EpSquare;
        HalfmoveClock = u.HalfmoveClock;

        // If we promoted, swap the promoted piece back to a pawn so we can move
        // it back as a pawn.
        Piece nowOnTo = Squares[to];
        if (move.IsPromotion)
        {
            Piece pawn = whiteMoving ? Piece.WhitePawn : Piece.BlackPawn;
            Pieces[(int)nowOnTo] ^= 1UL << to;
            Pieces[(int)pawn] ^= 1UL << to;
            nowOnTo = pawn;
        }

        // Move the piece back.
        ulong fromTo = (1UL << from) | (1UL << to);
        Pieces[(int)nowOnTo] ^= fromTo;
        Squares[to] = Piece.None;
        Squares[from] = nowOnTo;

        // Restore captured piece.
        if (u.Captured != Piece.None)
        {
            int capSq = move.IsEnPassant
                ? (whiteMoving ? to - 8 : to + 8)
                : to;
            Pieces[(int)u.Captured] ^= 1UL << capSq;
            Squares[capSq] = u.Captured;
        }

        // Undo the castling rook move.
        if (move.Flag == MoveFlag.KingsideCastle)
        {
            if (whiteMoving) MoveRookForCastle(5, 7);
            else MoveRookForCastle(61, 63);
        }
        else if (move.Flag == MoveFlag.QueensideCastle)
        {
            if (whiteMoving) MoveRookForCastle(3, 0);
            else MoveRookForCastle(59, 56);
        }

        RebuildOccupancy();
    }

    public void Validate()
    {
        ulong w = 0, b = 0;
        for (int p = 0; p < 12; p++)
        {
            ulong pieces = Pieces[p];

            // No square is claimed by two piece bitboards at once.
            for (int q = p + 1; q < 12; q++)
                if ((pieces & Pieces[q]) != 0)
                    throw new InvalidOperationException(
                        $"Bitboards {(Piece)p} and {(Piece)q} overlap");

            // Every set bit must match the mailbox.
            ulong bb = pieces;
            while (bb != 0)
            {
                int sq = BitOperations.TrailingZeroCount(bb);
                if ((int)Squares[sq] != p)
                    throw new InvalidOperationException(
                        $"Bitboard says {(Piece)p} on {sq} but mailbox says {Squares[sq]}");
                bb &= bb - 1;
            }

            if (p < 6) w |= pieces; else b |= pieces;
        }

        // Mailbox → bitboards.
        for (int sq = 0; sq < 64; sq++)
        {
            Piece m = Squares[sq];
            if (m == Piece.None)
            {
                if (((w | b) & (1UL << sq)) != 0)
                    throw new InvalidOperationException($"Mailbox says empty on {sq} but bitboards say occupied");
            }
            else if ((Pieces[(int)m] & (1UL << sq)) == 0)
            {
                throw new InvalidOperationException($"Mailbox has {m} on {sq} but its bitboard doesn't");
            }
        }

        if (WhiteOccupied != w) throw new InvalidOperationException("WhiteOccupied out of sync");
        if (BlackOccupied != b) throw new InvalidOperationException("BlackOccupied out of sync");
        if (AllOccupied != (w | b)) throw new InvalidOperationException("AllOccupied out of sync");
    }   
}
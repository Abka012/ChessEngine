using System.Numerics;

public sealed partial class Position
{
    /// <summary>
    /// Apply a move to the position, updating bitboards, mailbox, castling rights,
    /// en passant square, halfmove clock, fullmove number, and Polyglot hash.
    /// The move must be legal (from <see cref="LegalMoveGenerator.Generate"/>).
    /// </summary>
    /// <param name="move">Move to apply.</param>
    public void MakeMove(Move move)
    {
        int from = move.From;
        int to   = move.To;
        Piece moving = Squares[from];

        bool whiteMoving = WhiteToMove;     // the side doing the move

        Piece captured = move.IsEnPassant
            ? (whiteMoving ? Piece.BlackPawn : Piece.WhitePawn)
            : Squares[to];

        // --- Incremental hash update (XOR is self-inverse) -----------------
        int oldRights = (int)Castling;
        int oldEp = EpSquare;
        int newEp = move.Flag == MoveFlag.DoublePawnPush
            ? (whiteMoving ? to - 8 : to + 8)
            : -1;

        // The EP file is only part of the Polyglot key when a capture is actually
        // available, so compute the old contribution before changing the board.
        ulong oldEpKey = PolyglotHash.EnPassantKey(this, oldEp, whiteMoving);

        ulong h = Hash;

        // moving piece: from -> to
        int pi = PieceIndex(moving);
        h ^= TableRef(pi * 64 + from);
        h ^= TableRef(pi * 64 + to);

        // captured piece removed
        if (captured != Piece.None)
        {
            int capSq = move.IsEnPassant
                ? (whiteMoving ? to - 8 : to + 8)
                : to;
            h ^= TableRef(PieceIndex(captured) * 64 + capSq);
        }

        // promotion: pawn that landed on `to` becomes the promo piece
        if (move.IsPromotion)
        {
            int pawnPi = PieceIndex(whiteMoving ? Piece.WhitePawn : Piece.BlackPawn);
            Piece promo = ApplyPromoPiece(moving, move.PromotionPieceIndex);
            int promoPi = PieceIndex(promo);
            h ^= TableRef(pawnPi * 64 + to);
            h ^= TableRef(promoPi * 64 + to);
        }

        // castling rook move
        if (move.Flag == MoveFlag.KingsideCastle)
        {
            int rFrom = whiteMoving ? 7 : 63;
            int rTo   = whiteMoving ? 5 : 61;
            int rPi = PieceIndex(whiteMoving ? Piece.WhiteRook : Piece.BlackRook);
            h ^= TableRef(rPi * 64 + rFrom);
            h ^= TableRef(rPi * 64 + rTo);
        }
        else if (move.Flag == MoveFlag.QueensideCastle)
        {
            int rFrom = whiteMoving ? 0 : 56;
            int rTo   = whiteMoving ? 3 : 59;
            int rPi = PieceIndex(whiteMoving ? Piece.WhiteRook : Piece.BlackRook);
            h ^= TableRef(rPi * 64 + rFrom);
            h ^= TableRef(rPi * 64 + rTo);
        }

        // castling rights (updated below)
        int newRights = (int)(Castling & CastlingRightsMask[from] & CastlingRightsMask[to]);
        h ^= CastlingContrib(oldRights) ^ CastlingContrib(newRights);

        // side to move flips
        h ^= TableRef(780);

        // 1. Save irreversible state (hash BEFORE this move)
        _undoStack[_undoTop++] = new UndoInfo
        {
            Castling      = Castling,
            EpSquare      = EpSquare,
            HalfmoveClock = HalfmoveClock,
            Captured      = captured,
            Hash          = Hash,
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

        // 8. En-passant hash contribution for the new position. The old and new
        // contributions are conditional on an available capture, so the
        // incremental key stays identical to PolyglotHash.Compute.
        ulong newEpKey = PolyglotHash.EnPassantKey(this, newEp, WhiteToMove);
        h ^= oldEpKey ^ newEpKey;
        Hash = h;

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

    /// <summary>
    /// Create a deep copy of the position, including the undo stack and hash.
    /// Used by parallel root search (one clone per worker thread).
    /// </summary>
    /// <returns>A new independent copy of this position.</returns>
    public Position Clone()
    {
        var clone = new Position();
        Array.Copy(Pieces, clone.Pieces, Pieces.Length);
        Array.Copy(Squares, clone.Squares, Squares.Length);
        clone.WhiteOccupied = WhiteOccupied;
        clone.BlackOccupied = BlackOccupied;
        clone.AllOccupied = AllOccupied;
        clone.WhiteToMove = WhiteToMove;
        clone.Castling = Castling;
        clone.EpSquare = EpSquare;
        clone.HalfmoveClock = HalfmoveClock;
        clone.FullmoveNumber = FullmoveNumber;
        clone.Hash = Hash;
        Array.Copy(_undoStack, clone._undoStack, _undoStack.Length);
        clone._undoTop = _undoTop;
        return clone;
    }

    /// <summary>
    /// Undo a previously applied move, restoring the position to its prior state
    /// (including Polyglot hash from the saved <see cref="UndoInfo"/>).
    /// </summary>
    /// <param name="move">Move to undo (must be the last move applied).</param>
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

        Hash = u.Hash;
        RebuildOccupancy();
    }

    /// <summary>
    /// Apply a null move (pass the turn) for null-move pruning. The board does
    /// not change; the en-passant square is cleared, the side flips, and the
    /// halfmove clock advances. Must be paired with <see cref="UnmakeNullMove"/>.
    /// </summary>
    public void MakeNullMove()
    {
        _undoStack[_undoTop++] = new UndoInfo
        {
            Castling = Castling,
            EpSquare = EpSquare,
            HalfmoveClock = HalfmoveClock,
            Captured = Piece.None,
            Hash = Hash,
        };

        ulong h = Hash;
        h ^= PolyglotHash.EnPassantKey(this, EpSquare, WhiteToMove);
        h ^= PolyglotHash.SideToMoveKey;

        EpSquare = -1;
        HalfmoveClock++;
        WhiteToMove = !WhiteToMove;
        Hash = h;
    }

    /// <summary>Undo a null move applied by <see cref="MakeNullMove"/>.</summary>
    public void UnmakeNullMove()
    {
        UndoInfo u = _undoStack[--_undoTop];
        WhiteToMove = !WhiteToMove;
        Castling = u.Castling;
        EpSquare = u.EpSquare;
        HalfmoveClock = u.HalfmoveClock;
        Hash = u.Hash;
    }

    private static int PieceIndex(Piece p)
    {
        int kind = (int)p % 6;        // 0=P,1=N,2=B,3=R,4=Q,5=K
        bool white = (int)p < 6;      // WhitePawn..WhiteKing = 0..5
        // Standard Polyglot: black pieces get even indices, white get odd.
        return kind * 2 + (white ? 1 : 0);
    }

    private static ulong TableRef(int index) => PolyglotHash.Table[index];

    private static ulong CastlingContrib(int rights)
    {
        ulong h = 0;
        if ((rights & (int)CastlingRights.WhiteKingside) != 0) h ^= PolyglotHash.Table[768];
        if ((rights & (int)CastlingRights.WhiteQueenside) != 0) h ^= PolyglotHash.Table[769];
        if ((rights & (int)CastlingRights.BlackKingside) != 0) h ^= PolyglotHash.Table[770];
        if ((rights & (int)CastlingRights.BlackQueenside) != 0) h ^= PolyglotHash.Table[771];
        return h;
    }

    private static Piece ApplyPromoPiece(Piece moving, int promoIndex)
    {
        bool white = (int)moving < 6;
        int offset = white ? 0 : 6;
        return (Piece)(offset + 1 + promoIndex); // 1=N,2=B,3=R,4=Q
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
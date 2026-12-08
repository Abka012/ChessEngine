using System;

// int Square(int file, int rank) => rank * 8 + file;
// int FileOf(int sq)             => sq & 7;
// int RankOf(int sq)             => sq >> 3;

public enum Piece : byte
{
    WhitePawn, WhiteKnight, WhiteBishop, WhiteRook, WhiteQueen, WhiteKing,
    BlackPawn, BlackKnight, BlackBishop, BlackRook, BlackQueen, BlackKing,
    None,
}

[Flags]
public enum CastlingRights : byte
{
    None = 0,
    WhiteKingside = 1,
    WhiteQueenside = 2,
    BlackKingside = 4,
    BlackQueenside = 8,
}

public struct UndoInfo
{
    public CastlingRights Castling;
    public int            EpSquare;
    public int            HalfmoveClock;
    public Piece          Captured;      // Piece. None for non-captures
    public ulong          Hash;          // position hash before the move
}

/// <summary>
/// Chess position: bitboards, mailbox, occupancy, castling rights, en passant square,
/// halfmove clock, fullmove number, side to move, and Polyglot hash.
/// </summary>
public sealed partial class Position
{
    // 12 bitboards, indexed by (int)Piece (0..11)
    public ulong[] Pieces = new ulong[12];

    // 8×8 mailbox — Piece.None on empty squares
    public Piece[] Squares = new Piece[64];

    // Aggregate occupancy, kept in sync with Pieces
    public ulong WhiteOccupied;
    public ulong BlackOccupied;
    public ulong AllOccupied;

    // Irreversible state
    public bool WhiteToMove;
    public CastlingRights Castling;
    public int EpSquare;        // -1 if none
    public int HalfmoveClock;
    public int FullmoveNumber;
    public ulong Hash;          // Zobrist/Polyglot key of the position

    internal readonly UndoInfo[] _undoStack = new UndoInfo[1024];
    internal int _undoTop;

    static readonly CastlingRights[] CastlingRightsMask = BuildCastlingMask();

    static CastlingRights[] BuildCastlingMask()
    {
        var m = new CastlingRights[64];
        for (int i = 0; i < 64; i++)
            m[i] = (CastlingRights)0xF;   // all bits set = no change

        // White rooks
        m[0] &= ~CastlingRights.WhiteQueenside;   // a1
        m[7] &= ~CastlingRights.WhiteKingside;    // h1
        // White king
        m[4] &= ~(CastlingRights.WhiteKingside | CastlingRights.WhiteQueenside);
        // Black rooks
        m[56] &= ~CastlingRights.BlackQueenside;   // a8
        m[63] &= ~CastlingRights.BlackKingside;    // h8
        // Black king
        m[60] &= ~(CastlingRights.BlackKingside | CastlingRights.BlackQueenside);

        return m;
    }
   
    void ApplySpecialMoves(Move move, int to, Piece captured, bool whiteMoving)
    {
        switch (move.Flag)
        {
            case MoveFlag.EnPassant:
            {
                // Captured pawn is one rank behind the to-square (from the mover's POV).
                int capSq = whiteMoving ? to - 8 : to + 8;
                Pieces[(int)captured] ^= 1UL << capSq;
                Squares[capSq] = Piece.None;
                break;
            }
            case MoveFlag.KingsideCastle:
                if (whiteMoving) MoveRookForCastle(7, 5);     // white  h1 → f1
                else             MoveRookForCastle(63, 61);   // black  h8 → f8
                break;
    
            case MoveFlag.QueensideCastle:
                if (whiteMoving) MoveRookForCastle(0, 3);     // white  a1 → d1
                else             MoveRookForCastle(56, 59);   // black  a8 → d8
                break;
    
            default:
                if (move.IsPromotion)
                {
                    // The pawn was placed on `to` in step 4. Replace it with the promo piece.
                    Piece pawn  = whiteMoving ? Piece.WhitePawn : Piece.BlackPawn;
                    int colorOffset = whiteMoving ? 0 : 6;       // 0 = white pieces, 6 = black
                    Piece promo = (Piece)(colorOffset + 1 + move.PromotionPieceIndex);
                    Pieces[(int)pawn]  ^= 1UL << to;
                    Pieces[(int)promo] ^= 1UL << to;
                    Squares[to] = promo;
                }
                break;
        }
    }
    
    void MoveRookForCastle(int rookFrom, int rookTo)
    {
        Piece rook = Squares[rookFrom];
        ulong fromTo = (1UL << rookFrom) | (1UL << rookTo);
        Pieces[(int)rook] ^= fromTo;
        Squares[rookFrom] = Piece.None;
        Squares[rookTo]   = rook;
    }
}
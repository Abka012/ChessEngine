// Stores the bitboards for each chess piece.
// Each bit represents a square on the chessboard.
public class Pieces
{
    // White pieces
    public ulong WhitePawns { get; set; }
    public ulong WhiteKnights { get; set; }
    public ulong WhiteBishops { get; set; }
    public ulong WhiteRooks { get; set; }
    public ulong WhiteQueens { get; set; }
    public ulong WhiteKing { get; set; }

    // Black pieces
    public ulong BlackPawns { get; set; }
    public ulong BlackKnights { get; set; }
    public ulong BlackBishops { get; set; }
    public ulong BlackRooks { get; set; }
    public ulong BlackQueens { get; set; }
    public ulong BlackKing { get; set; }

    // Returns all squares occupied by white pieces.
    public ulong WhiteOccupancy =>
        WhitePawns | WhiteKnights | WhiteBishops |
        WhiteRooks | WhiteQueens | WhiteKing;

    // Returns all squares occupied by black pieces.
    public ulong BlackOccupancy =>
        BlackPawns | BlackKnights | BlackBishops |
        BlackRooks | BlackQueens | BlackKing;

    // Returns all occupied squares.
    public ulong AllOccupancy =>
        WhiteOccupancy | BlackOccupancy;

    // Initializes all pieces in the standard chess starting postion
    public void InitializeStartingPosition()
    {
        // White pieces
        WhitePawns = 0x000000000000FF00UL;
        WhiteKnights = 0x0000000000000042UL;
        WhiteBishops = 0x0000000000000024UL;
        WhiteRooks = 0x0000000000000081UL;
        WhiteQueens = 0x0000000000000008UL;
        WhiteKing = 0x0000000000000010UL;

        // Black pieces
        BlackPawns = 0x00FF000000000000UL;
        BlackKnights = 0x4200000000000000UL;
        BlackBishops = 0x2400000000000000UL;
        BlackRooks = 0x8100000000000000UL;
        BlackQueens = 0x0800000000000000UL;
        BlackKing = 0x1000000000000000UL;
    }
}

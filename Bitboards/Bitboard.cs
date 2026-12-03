// Represents a chessboard using a 64-bit unsigned integer.
// Each bit corresponds to one square on the chessboard.
public class Bitboard
{
    private ulong board;

    // Initializes an empty bitboard.
    public Bitboard()
    {
        board = 0UL;
    }

    // Sets a bit at the specified square.
    public void SetSquare(int square)
    {
        board |= 1UL << square;
    }

    // Clears a bit at the specified square.
    public void ClearSquare(int square)
    {
        board &= ~(1UL << square);
    }

    // Checks whether a square is occupied.
    public bool IsSquareOccupied(int square)
    {
        return (board & (1UL << square)) != 0;
    }

    // Returns the bitboard value.
    public ulong GetBoard()
    {
        return board;
    }
}

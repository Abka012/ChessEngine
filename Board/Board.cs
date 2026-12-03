// Represents the current state of a chess game.
public class Board
{
    public Pieces Pieces { get; private set; }

    public bool WhiteToMove { get; set; } = true;

    public Board()
    {
        Pieces = new Pieces();
        Pieces.InitializeStartingPosition();
    }
}

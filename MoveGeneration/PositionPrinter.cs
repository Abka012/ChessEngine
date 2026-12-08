using System.Text;

public static class PositionPrinter
{
    static readonly char[] PieceChars =
    {
        'P', 'N', 'B', 'R', 'Q', 'K',   // White
        'p', 'n', 'b', 'r', 'q', 'k',   // Black
        '.',                             // None
    };

    public static string Render(Position pos)
    {
        var sb = new StringBuilder();

        sb.AppendLine("    a   b   c   d   e   f   g   h");
        sb.AppendLine("  +---+---+---+---+---+---+---+---+");

        for (int rank = 7; rank >= 0; rank--)
        {
            sb.Append((rank + 1).ToString().PadLeft(2)).Append(' ');

            for (int file = 0; file < 8; file++)
            {
                Piece p = pos.Squares[rank * 8 + file];
                sb.Append("| ");
                sb.Append(PieceChars[(int)p]);
                sb.Append(' ');
            }

            sb.AppendLine("|");
            sb.AppendLine("  +---+---+---+---+---+---+---+---+");
        }

        sb.AppendLine();
        sb.Append("Side to move:   ").AppendLine(pos.WhiteToMove ? "white" : "black");
        sb.Append("Castling:       ").AppendLine(Fen.Write(pos).Split(' ')[2]);
        sb.Append("En passant:     ").AppendLine(pos.EpSquare < 0 ? "-" : SquareName(pos.EpSquare));
        sb.Append("Halfmove clock: ").AppendLine(pos.HalfmoveClock.ToString());
        sb.Append("Fullmove:       ").AppendLine(pos.FullmoveNumber.ToString());

        return sb.ToString();
    }

    static string SquareName(int sq) =>
        $"{(char)('a' + (sq & 7))}{(char)('1' + (sq >> 3))}";
}

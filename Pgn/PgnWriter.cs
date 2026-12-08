using System.Numerics;
using System.Text;

namespace ChessEngine.Pgn;

public static class PgnWriter
{
    public static string WriteGame(
        string whiteName,
        string blackName,
        string result,
        List<string> uciMoves,
        string initialFen = Fen.Initial)
    {
        var sb = new StringBuilder();

        // Headers
        sb.Append("[Event \"Chess Engine Game\"]").AppendLine();
        sb.Append("[Site \"Local\"]").AppendLine();
        sb.Append($"[Date \"{DateTime.Now:yyyy.MM.dd}\"]").AppendLine();
        sb.Append("[Round \"1\"]").AppendLine();
        sb.Append($"[White \"{whiteName}\"]").AppendLine();
        sb.Append($"[Black \"{blackName}\"]").AppendLine();
        sb.Append($"[Result \"{result}\"]").AppendLine();
        sb.AppendLine();

        // Replay moves and convert to SAN
        Position pos = Fen.Parse(initialFen);
        var sanMoves = new List<string>();

        foreach (string uci in uciMoves)
        {
            if (!Move.TryFromUci(uci, pos, out Move move))
            {
                sanMoves.Add("?");
                break;
            }

            string san = MoveToSan(pos, move);
            sanMoves.Add(san);

            pos.MakeMove(move);
        }

        // Write numbered move pairs
        for (int i = 0; i < sanMoves.Count; i += 2)
        {
            int moveNumber = i / 2 + 1;
            sb.Append(moveNumber).Append('.').Append(' ').Append(sanMoves[i]);
            if (i + 1 < sanMoves.Count)
            {
                sb.Append(' ').Append(sanMoves[i + 1]);
            }
            sb.AppendLine();
        }

        sb.Append(result).AppendLine();

        return sb.ToString();
    }

    static string MoveToSan(Position pos, Move move)
    {
        // Castling
        if (move.IsCastle)
        {
            return move.To == 6 || move.To == 62 ? "O-O" : "O-O-O";
        }

        // Piece letter
        Piece moving = pos.Squares[move.From];
        string pieceLetter = moving switch
        {
            Piece.WhitePawn or Piece.BlackPawn => "",
            Piece.WhiteKnight or Piece.BlackKnight => "N",
            Piece.WhiteBishop or Piece.BlackBishop => "B",
            Piece.WhiteRook or Piece.BlackRook => "R",
            Piece.WhiteQueen or Piece.BlackQueen => "Q",
            Piece.WhiteKing or Piece.BlackKing => "K",
            _ => "",
        };

        // Capture
        bool isCapture = move.IsCapture || pos.Squares[move.To] != Piece.None;
        string capture = isCapture ? "x" : "";

        // Pawn captures need the source file disambiguator (e.g. exd5)
        string pawnCaptureFile = pieceLetter == "" && isCapture
            ? SquareName(move.From)[0].ToString()
            : "";

        // Destination
        string dest = SquareName(move.To);

        // Promotion
        string promo = move.IsPromotion
            ? "=" + (move.PromotionPieceIndex switch
            {
                0 => "N",
                1 => "B",
                2 => "R",
                _ => "Q",
            })
            : "";

        // Validate the move before applying it to the position
        if (move.From < 0 || move.From >= 64 || move.To < 0 || move.To >= 64)
            return "?";

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);
        bool isLegal = false;
        for (int i = 0; i < n; i++)
        {
            if (legal[i].From == move.From && legal[i].To == move.To &&
                (!move.IsPromotion || legal[i].PromotionPieceIndex == move.PromotionPieceIndex))
            {
                isLegal = true;
                break;
            }
        }

        if (!isLegal)
            return "?";

        // Check / checkmate — evaluate on the position AFTER the move, so that
        // LegalMoveGenerator generates the opponent's escape moves (not ours).
        pos.MakeMove(move);
        bool gaveCheck = IsInCheck(pos);

        string check = "";
        if (gaveCheck)
        {
            Span<Move> checkLegal = stackalloc Move[256];
            int checkN = LegalMoveGenerator.Generate(pos, checkLegal);
            bool hasLegal = checkN > 0;
            check = hasLegal ? "+" : "#";
        }

        pos.UnmakeMove(move);

        // Disambiguation: if another piece of the same type can reach the same square
        string disambiguation = ComputeDisambiguation(pos, move);

        return $"{pieceLetter}{disambiguation}{pawnCaptureFile}{capture}{dest}{promo}{check}";
    }

    static string ComputeDisambiguation(Position pos, Move move)
    {
        Piece moving = pos.Squares[move.From];
        int kind = (int)moving % 6; // 0=pawn, 1=knight, 2=bishop, 3=rook, 4=queen, 5=king

        // Pawns and kings don't need disambiguation
        if (kind == 0 || kind == 5)
            return "";

        bool white = moving < Piece.BlackPawn;

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);

        int fromFile = move.From & 7;
        int fromRank = move.From >> 3;

        bool sameFile = false;
        bool sameRank = false;
        bool anyOther = false;

        for (int i = 0; i < n; i++)
        {
            if (legal[i].From == move.From)
                continue;

            Piece other = pos.Squares[legal[i].From];
            if (other == Piece.None || (other < Piece.BlackPawn) != white)
                continue;

            int otherKind = (int)other % 6;
            if (otherKind != kind)
                continue;

            if (legal[i].To != move.To)
                continue;

            anyOther = true;
            if ((legal[i].From & 7) == fromFile) sameFile = true;
            if ((legal[i].From >> 3) == fromRank) sameRank = true;
        }

        if (!anyOther)
            return "";

        // FIDE disambiguation (matches python-chess):
        if (sameFile && sameRank)
            return SquareName(move.From);          // full square (rare/defensive)
        if (sameFile)
            return $"{(char)('1' + fromRank)}";    // rank only: another piece shares the file
        return $"{(char)('a' + fromFile)}";        // file only (default)
    }

    static bool IsInCheck(Position pos)
    {
        bool white = pos.WhiteToMove;
        int kingSq = BitOperations.TrailingZeroCount(
            pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)]);
        int them = white ? 1 : 0;
        ulong enemyRQ = pos.Pieces[(int)(them == 0 ? Piece.WhiteRook : Piece.BlackRook)]
                     | pos.Pieces[(int)(them == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        ulong enemyBQ = pos.Pieces[(int)(them == 0 ? Piece.WhiteBishop : Piece.BlackBishop)]
                     | pos.Pieces[(int)(them == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        ulong enemyKnights = pos.Pieces[(int)(them == 0 ? Piece.WhiteKnight : Piece.BlackKnight)];
        ulong enemyKing = pos.Pieces[(int)(them == 0 ? Piece.WhiteKing : Piece.BlackKing)];
        ulong enemyPawns = pos.Pieces[(int)(them == 0 ? Piece.WhitePawn : Piece.BlackPawn)];

        ulong occ = pos.AllOccupied;

        if ((Attacks.Pawn[1 - them, kingSq] & enemyPawns) != 0) return true;
        if ((Attacks.Knight[kingSq] & enemyKnights) != 0) return true;
        if ((Attacks.King[kingSq] & enemyKing) != 0) return true;
        if ((Magic.BishopAttacks(kingSq, occ) & enemyBQ) != 0) return true;
        if ((Magic.RookAttacks(kingSq, occ) & enemyRQ) != 0) return true;

        return false;
    }

    static string SquareName(int sq) =>
        $"{(char)('a' + (sq & 7))}{(char)('1' + (sq >> 3))}";
}

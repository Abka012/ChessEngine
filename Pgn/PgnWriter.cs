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
        string initialFen = Fen.Initial,
        List<string>? fullMoveHistory = null)
    {
        // Validate every move up front so we never emit an incomplete or
        // invalid PGN with a "?" placeholder. All moves must be legal from
        // their respective positions.
        Position pos = Fen.Parse(initialFen);
        List<Move> moves = new();
        int historyMoveCount = 0;
        string[] initFields = initialFen.Split(' ');
        bool blackToMove = initFields.Length > 1 && initFields[1] == "b";
        int fullmoveNumber = initFields.Length > 5 && int.TryParse(initFields[5], out int _fm) ? _fm : 1;

        // Try to use full move history if provided. If replay fails (e.g., the
        // history moves don't actually lead to the starting FEN), fall back to
        // FEN-based move numbering.
        bool useHistory = false;
        if (fullMoveHistory is not null && fullMoveHistory.Count > 0)
        {
            try
            {
                pos = Fen.Parse(Fen.Initial);
                foreach (string uci in fullMoveHistory)
                {
                    if (!Move.TryFromUci(uci, pos, out Move move))
                        throw new InvalidOperationException(
                            $"Illegal history move {uci} at position {Fen.Write(pos)}.");
                    pos.MakeMove(move);
                }
                // The replayed position must match the starting FEN exactly;
                // otherwise the history is for a different position and we
                // must fall back to FEN-based numbering.
                if (Fen.Write(pos) != initialFen)
                    throw new InvalidOperationException(
                        $"History replays to {Fen.Write(pos)}, not start FEN {initialFen}.");
                useHistory = true;
                historyMoveCount = fullMoveHistory.Count;
                // History moves replay from Fen.Initial, so numbering starts at 1.
                // After all history plies are applied, fullmoveNumber will be
                // correct for the match moves that follow.
                blackToMove = false;  // White to move from Fen.Initial
                fullmoveNumber = 1;
            }
            catch
            {
                useHistory = false;
            }
        }

        if (!useHistory)
        {
            pos = Fen.Parse(initialFen);
            historyMoveCount = 0;
            blackToMove = initFields.Length > 1 && initFields[1] == "b";
            fullmoveNumber = initFields.Length > 5 && int.TryParse(initFields[5], out int fm)
                ? fm
                : 1;
        }

        moves = new List<Move>(uciMoves.Count);
        foreach (string uci in uciMoves)
        {
            if (!Move.TryFromUci(uci, pos, out Move move))
                throw new InvalidOperationException(
                    $"Illegal move {uci} at position {Fen.Write(pos)}; cannot write PGN.");
            moves.Add(move);
            pos.MakeMove(move);
        }

        var sb = new StringBuilder();

        // Headers
        sb.Append("[Event \"Chess Engine Game\"]").AppendLine();
        sb.Append("[Site \"Local\"]").AppendLine();
        sb.Append($"[Date \"{DateTime.Now:yyyy.MM.dd}\"]").AppendLine();
        sb.Append("[Round \"1\"]").AppendLine();
        sb.Append($"[White \"{whiteName}\"]").AppendLine();
        sb.Append($"[Black \"{blackName}\"]").AppendLine();

        // PGN requires SetUp/FEN tags when the game does not start from the
        // standard initial position AND we don't have a complete history from
        // Fen.Initial. When useHistory is true, the PGN is self-contained from
        // the standard starting position, so no SetUp/FEN headers are needed.
        bool nonStandard = initialFen != Fen.Initial && !useHistory;
        if (nonStandard)
        {
            sb.Append("[SetUp \"1\"]").AppendLine();
            sb.Append($"[FEN \"{initialFen}\"]").AppendLine();
        }

        sb.Append($"[Result \"{result}\"]").AppendLine();
        sb.AppendLine();

        // Replay and convert to SAN, writing numbered move pairs as we go.
        // Re-parse the position and replay full history first (if any), then
        // write all moves (history + match moves) to the PGN movetext.
        pos = useHistory ? Fen.Parse(Fen.Initial) : Fen.Parse(initialFen);
        var allMoves = new List<Move>(moves.Count + historyMoveCount);
        if (useHistory)
        {
            foreach (string uci in fullMoveHistory!)
            {
                Move.TryFromUci(uci, pos, out Move move);
                allMoves.Add(move);
                pos.MakeMove(move);
            }
        }
        foreach (Move m in moves)
        {
            allMoves.Add(m);
        }

        // Re-parse from scratch for the SAN generation pass so moves are
        // converted from the correct starting positions.
        pos = useHistory ? Fen.Parse(Fen.Initial) : Fen.Parse(initialFen);

        bool lineOpen = false; // true if White's move has been written but not Black's
        bool whiteTurn = !blackToMove; // track whose turn it is
        for (int i = 0; i < allMoves.Count; i++)
        {
            Move move = allMoves[i];
            string san = MoveToSan(pos, move);
            pos.MakeMove(move);

            if (whiteTurn)
            {
                // White's move: start a new numbered line.
                if (lineOpen)
                    sb.AppendLine(); // close previous line if game ended on White
                sb.Append(fullmoveNumber).Append(". ").Append(san);
                lineOpen = true;
            }
            else
            {
                // Black's move.
                if (i == 0 && blackToMove)
                {
                    // Black moves first from the starting position: use "N..."
                    // notation (e.g. "1... Nf6" or "4... Nf6").
                    sb.Append(fullmoveNumber).Append("... ").Append(san);
                }
                else
                {
                    // Black's move follows White's on the same line.
                    sb.Append(" ").Append(san);
                }

                // After Black completes a move, advance the fullmove number.
                fullmoveNumber++;
                lineOpen = false;
                sb.AppendLine();
            }

            whiteTurn = !whiteTurn;
        }

        // If the game ends on White's move, close the line.
        if (lineOpen)
            sb.AppendLine();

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

        // Validate the move is legal before applying it.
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
            throw new InvalidOperationException($"Illegal move {move.ToUci()} at {Fen.Write(pos)}.");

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

        // Disambiguation: if another piece of the same type can reach the same
        // square on the position BEFORE the move.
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

        // FIDE disambiguation:
        //   - same file & same rank  → full square (defensive, can't happen for distinct pieces)
        //   - same file only         → rank disambiguation (another piece shares the file)
        //   - different files        → file disambiguation (default)
        if (sameFile && sameRank)
            return SquareName(move.From);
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

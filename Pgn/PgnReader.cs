using System.Numerics;
using System.Text.RegularExpressions;

namespace ChessEngine.Pgn;

/// <summary>
/// Parses PGN (Portable Game Notation) game text into headers and a sequence
/// of legal UCI moves. Supports SAN move replay from both the standard
/// starting position and custom FEN positions (via <c>[SetUp "1"]</c> /
/// <c>[FEN "..."]</c> tags).
/// </summary>
public static class PgnReader
{
    /// <summary>
    /// Parsed PGN game: headers plus the list of UCI moves.
    /// </summary>
    public sealed class ParsedGame
    {
        /// <summary>PGN header tags (case-insensitive keys).</summary>
        public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>UCI moves in play order (e.g. "e2e4", "e7e8q").</summary>
        public List<string> Moves { get; } = new();

        /// <summary>Whether the game starts from a non-standard position.</summary>
        public bool IsSetUp => Headers.TryGetValue("SetUp", out var setup) && setup == "1";

        /// <summary>The FEN of the starting position, or null when standard.</summary>
        public string? Fen =>
            IsSetUp && Headers.TryGetValue("FEN", out var fen) ? fen : null;
    }

    /// <summary>Parse PGN text into headers and UCI moves.</summary>
    /// <param name="pgn">PGN game text.</param>
    /// <returns>A <see cref="ParsedGame"/> with headers and UCI moves.</returns>
    /// <exception cref="FormatException">If the PGN is malformed.</exception>
    public static ParsedGame Parse(string pgn)
    {
        var game = new ParsedGame();

        // Split headers from movetext: headers end at the first blank line.
        int headerEnd = pgn.IndexOf("\n\n", StringComparison.Ordinal);
        string headerSection = headerEnd >= 0 ? pgn[..headerEnd] : pgn;
        string movetext = headerEnd >= 0 ? pgn[(headerEnd + 2)..] : "";

        foreach (string rawLine in headerSection.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0) continue;

            // Parse [Tag "value"] manually (handles escaped quotes "" inside values).
            if (!line.StartsWith("[", StringComparison.Ordinal) ||
                !line.EndsWith("]", StringComparison.Ordinal))
                throw new FormatException($"Invalid PGN header line: {line}");

            string inner = line[1..^1].Trim();
            int space = inner.IndexOf(' ');
            if (space < 0)
                throw new FormatException($"Invalid PGN header line: {line}");

            string tag = inner[..space];
            string rest = inner[(space + 1)..].Trim();

            if (!rest.StartsWith("\"", StringComparison.Ordinal) ||
                !rest.EndsWith("\"", StringComparison.Ordinal))
                throw new FormatException($"Invalid PGN header line: {line}");

            // Unescape the value: "" -> "
            string value = rest[1..^1].Replace("\"\"", "\"");
            game.Headers[tag] = value;
        }

        // Extract move tokens: strip move numbers, annotations, and the result.
        string text = movetext;

        // Remove result markers.
        text = Regex.Replace(text, @"\b(1-0|0-1|1/2-1/2|\*)\b", " ");

        // Remove move numbers like "1.", "12.", "34...". Word boundary before
        // the digits (no boundary after, since '.' is not a word char).
        text = Regex.Replace(text, @"\b\d+[.]{1,3}", " ");

        // Remove comments in braces or parentheses, e.g. "{ comment }" or "(variation)".
        text = Regex.Replace(text, @"\{[^}]*\}", " ");
        text = Regex.Replace(text, @"\([^\)]*\)", " ");

        // Remove annotation glyphs (!, ?, !!, ??, !?, ?!, and NAGs like $123).
        text = Regex.Replace(text, @"\$\d+", " ");
        text = Regex.Replace(text, @"[!?]+", " ");

        // Normalize line endings to spaces, then split on whitespace to get raw SAN tokens.
        string normalized = text.Replace('\n', ' ').Replace('\r', ' ');
        var tokens = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Position pos = game.Fen is not null ? Fen.Parse(game.Fen) : Fen.Parse(Fen.Initial);

        foreach (string token in tokens)
        {
            string san = SanitizeSan(token);
            if (san.Length == 0) continue;

            Move move = SanToMove(pos, san);
            game.Moves.Add(move.ToUci());
            pos.MakeMove(move);
        }

        return game;
    }

    // Strip only surrounding quotes from SAN tokens. Check (+) and
    // checkmate (#) markers are significant and must be preserved so they
    // match the SAN produced by SanForMove.
    static string SanitizeSan(string san)
    {
        return san.Trim('"');
    }

    /// <summary>
    /// Convert a SAN move token to a <see cref="Move"/> by matching it against
    /// the position's legal moves.
    /// </summary>
    static Move SanToMove(Position pos, string san)
    {
        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);

        foreach (Move m in legal)
        {
            string sanCandidate = SanForMove(pos, m);
            if (sanCandidate == san)
                return m;
        }

        throw new FormatException($"Illegal SAN move '{san}' at position {Fen.Write(pos)}.");
    }

    /// <summary>
    /// Produce the SAN for a move on the given position (duplicate of the
    /// writer's logic so the reader can match tokens to legal moves).
    /// </summary>
    static string SanForMove(Position pos, Move move)
    {
        if (move.IsCastle)
            return move.To == 6 || move.To == 62 ? "O-O" : "O-O-O";

        Piece moving = pos.Squares[move.From];
        if (moving == Piece.None)
            throw new InvalidOperationException(
                $"No piece on from-square {move.From} in SanForMove at {Fen.Write(pos)}");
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

        bool isCapture = move.IsCapture || pos.Squares[move.To] != Piece.None;
        string capture = isCapture ? "x" : "";
        string pawnCaptureFile = pieceLetter == "" && isCapture
            ? SquareName(move.From)[0].ToString()
            : "";
        string dest = SquareName(move.To);
        string promo = move.IsPromotion
            ? "=" + (move.PromotionPieceIndex switch
            {
                0 => "N",
                1 => "B",
                2 => "R",
                _ => "Q",
            })
            : "";

        pos.MakeMove(move);
        bool gaveCheck = IsInCheck(pos);
        string check = "";
        if (gaveCheck)
        {
            Span<Move> checkLegal = stackalloc Move[256];
            int checkN = LegalMoveGenerator.Generate(pos, checkLegal);
            check = checkN > 0 ? "+" : "#";
        }
        pos.UnmakeMove(move);

        string disambiguation = ComputeDisambiguation(pos, move);

        return $"{pieceLetter}{disambiguation}{pawnCaptureFile}{capture}{dest}{promo}{check}";
    }

    static string ComputeDisambiguation(Position pos, Move move)
    {
        Piece moving = pos.Squares[move.From];
        int kind = (int)moving % 6;
        if (kind == 0 || kind == 5)
            return "";

        bool white = moving < Piece.BlackPawn;

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);

        int fromFile = move.From & 7;
        int fromRank = move.From >> 3;
        bool sameFile = false, sameRank = false, anyOther = false;

        for (int i = 0; i < n; i++)
        {
            if (legal[i].From == move.From)
                continue;
            Piece other = pos.Squares[legal[i].From];
            if (other == Piece.None || (other < Piece.BlackPawn) != white)
                continue;
            if ((int)other % 6 != kind)
                continue;
            if (legal[i].To != move.To)
                continue;
            anyOther = true;
            if ((legal[i].From & 7) == fromFile) sameFile = true;
            if ((legal[i].From >> 3) == fromRank) sameRank = true;
        }

        if (!anyOther) return "";
        if (sameFile && sameRank) return SquareName(move.From);
        if (sameFile) return $"{(char)('1' + fromRank)}";
        return $"{(char)('a' + fromFile)}";
    }

    static bool IsInCheck(Position pos)
    {
        bool white = pos.WhiteToMove;
        int kingSq = BitOperations.TrailingZeroCount(
            pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)]);
        if (kingSq >= 64)
            return false;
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

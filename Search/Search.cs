using System.Diagnostics;
using System.Numerics;
using System.Threading;
using ChessEngine.OpeningBook;

public static partial class Search
{
    private const int Infinity = 1_000_000;
    internal const int Mate = 990_000;          // scores near this are mates
    internal const int MateScoreThreshold = Mate - 1_000;

    /// <summary>Whether a score represents a forced mate.</summary>
    internal static bool IsMateScore(int score) => Math.Abs(score) >= MateScoreThreshold;

    /// <summary>Full moves until mate for a mate score (UCI convention).</summary>
    internal static int MateDistance(int score)
    {
        int plies = Mate - Math.Abs(score);
        return (Math.Max(plies, 0) + 1) / 2;
    }

    private const int MaxQuiescenceDepth = 8;  // safety cap to avoid endless captures
    private const int MaxSearchPly = 128;      // hard cap for check extensions

    // MVV-LVA piece values.
    private static readonly int[] PieceValue = { 100, 320, 330, 500, 900, 0 }; // P, N, B, R, Q, K

    internal static TranspositionTable Table = new(1 << 21);

    /// <summary>Resize the transposition table (used by UCI setoption name Hash).</summary>
    public static void SetHashMebibytes(int mebibytes)
    {
        int bytes = mebibytes * 1024 * 1024;
        int entries = Math.Max(1 << 10, bytes / 16); // two 64-bit words per entry
        Table = new TranspositionTable(entries);
    }

    // Killer moves (two slots per ply) and history table for quiet-move ordering.
    private static readonly int[][] Killers = new int[2][];
    private static readonly int[] History = new int[12 * 64]; // [piece][square]

    // Per-search statistics counters, reset at the start of each Think() call.
    private static long _ttHits;
    private static long _betaCutoffs;
    private static long _qSearchNodes;
    private static int _selDepth;

    static Search()
    {
        Killers[0] = new int[1024];
        Killers[1] = new int[1024];
    }

    /// <summary>
    /// Searches for the best move using iterative deepening.
    /// Returns the best move from the last fully completed iteration if the
    /// search is cancelled or runs out of time.
    /// </summary>
    /// <param name="onIteration">Optional callback invoked after each completed depth iteration.</param>
    public static SearchResult Think(Position pos, SearchLimits limits, Action<SearchResult>? onIteration = null)
    {
        // The transposition table is intentionally kept between searches. It is
        // cleared by "ucinewgame" or when the hash size changes.
        if (limits.ClearTable)
            Table.Clear();
        Array.Clear(History, 0, History.Length);
        for (int i = 0; i < Killers.Length; i++)
            Array.Clear(Killers[i], 0, Killers[i].Length);

        // Reset per-search statistics counters.
        _ttHits = 0;
        _betaCutoffs = 0;
        _qSearchNodes = 0;
        _selDepth = 0;

        var sw = Stopwatch.StartNew();
        long nodes = 0;

        SearchResult best = new();
        Move bestMove = default;
        int bestScore = -Infinity;
        int previousScore = 0;

        List<ulong> repetition = BuildRepetition(limits.GameHistory, pos);
        int gameHistoryCount = repetition.Count;

        // Terminal and drawn roots must not enter iterative deepening. Without
        // this guard a checkmate/stalemate root completes 256 empty iterations
        // and reports a meaningless depth of 256.
        Span<Move> rootMoves = stackalloc Move[256];
        int legalRootMoves = LegalMoveGenerator.Generate(pos, rootMoves);
        if (legalRootMoves == 0)
        {
            bool inCheck = Legality.IsInCheck(pos);
            var terminal = new SearchResult
            {
                BestMove = default,
                Score = inCheck ? -Mate : 0,
                Depth = 0,
                Nodes = 0,
                Elapsed = sw.Elapsed,
                RequestedDepth = limits.MaxDepth,
                CompletedDepth = 0,
                CompletedNormally = true,
                Status = inCheck ? "Checkmate" : "Stalemate",
            };
            onIteration?.Invoke(terminal);
            return terminal;
        }

        if (pos.HalfmoveClock >= 100 || IsInsufficientMaterial(pos) ||
            IsRepetitionDraw(repetition, gameHistoryCount, pos.HalfmoveClock))
        {
            var draw = new SearchResult
            {
                BestMove = rootMoves[0],
                Score = 0,
                Depth = 0,
                Nodes = 0,
                Elapsed = sw.Elapsed,
                RequestedDepth = limits.MaxDepth,
                CompletedDepth = 0,
                CompletedNormally = true,
                Status = "Draw",
            };
            onIteration?.Invoke(draw);
            return draw;
        }

        // Depth 0 means quiescence only.
        if (limits.MaxDepth <= 0)
        {
            int score = 0;
            try
            {
                score = Quiescence(pos, -Infinity, Infinity, 0, 0, ref nodes, limits, sw, repetition, gameHistoryCount);
            }
            catch (OperationCanceledException)
            {
                // Keep a legal fallback move and a neutral score.
            }

            var result = new SearchResult
            {
                Elapsed = sw.Elapsed,
                BestMove = FindFallbackMove(pos),
                Score = score,
                Depth = 0,
                SelDepth = _selDepth,
                Nodes = nodes,
                RequestedDepth = 0,
                CompletedDepth = 0,
                CompletedNormally = true,
                TTHits = _ttHits,
                BetaCutoffs = _betaCutoffs,
                QSearchNodes = _qSearchNodes,
                Status = "Completed",
            };
            onIteration?.Invoke(result);
            return result;
        }

        bool completedNormally = true;
        int completedDepth = 0;

        try
        {
            for (int depth = 1; depth <= limits.MaxDepth; depth++)
            {
                CheckTime(sw, limits);

                // Aspiration windows: around the previous score, widening until
                // the result falls inside the window. Skip them for the first
                // few plies and for mate scores, where a wider window is cheap.
                int window = 50;
                bool aspiration = depth >= 4 && !IsMateScore(previousScore) &&
                                  previousScore > -MateScoreThreshold;
                int alpha = aspiration ? Math.Max(-Infinity, previousScore - window) : -Infinity;
                int beta = aspiration ? Math.Min(Infinity, previousScore + window) : Infinity;

                int score;
                Move iterationBest;
                while (true)
                {
                    score = SearchRoot(pos, depth, alpha, beta, limits, ref nodes, sw,
                        out iterationBest, repetition, gameHistoryCount);

                    if (aspiration && score <= alpha)
                    {
                        beta = (alpha + beta) / 2;
                        alpha = Math.Max(-Infinity, score - window);
                        window *= 2;
                        continue;
                    }

                    if (aspiration && score >= beta)
                    {
                        beta = Math.Min(Infinity, score + window);
                        alpha = Math.Max(-Infinity, alpha);
                        window *= 2;
                        continue;
                    }

                    break;
                }

                previousScore = score;
                bestMove = iterationBest;
                bestScore = score;
                completedDepth = depth;
                var result = new SearchResult
                {
                    BestMove = iterationBest,
                    Score = score,
                    Depth = depth,
                    SelDepth = _selDepth,
                    Nodes = nodes,
                    Elapsed = sw.Elapsed,
                    PrincipalVariation = BuildPrincipalVariation(pos, iterationBest),
                    RequestedDepth = limits.MaxDepth,
                    CompletedDepth = depth,
                    CompletedNormally = true,
                    TTHits = _ttHits,
                    BetaCutoffs = _betaCutoffs,
                    QSearchNodes = _qSearchNodes,
                    Status = "Completed",
                };
                onIteration?.Invoke(result);
                best.BestMove = iterationBest;
                best.Score = score;
                best.Depth = depth;
                best.SelDepth = _selDepth;
                best.Nodes = nodes;
                best.PrincipalVariation = result.PrincipalVariation;
                best.RequestedDepth = limits.MaxDepth;
                best.CompletedDepth = depth;
                best.CompletedNormally = true;
                best.TTHits = _ttHits;
                best.BetaCutoffs = _betaCutoffs;
                best.QSearchNodes = _qSearchNodes;
                best.Status = "Completed";

                // The soft limit is the point at which we should stop starting
                // new iterations. The hard limit is enforced inside the search.
                if (limits.SoftLimit is TimeSpan soft && sw.Elapsed >= soft)
                    break;

                // Once a forced mate has been proven, deeper iterations cannot
                // find a shorter mate (a shorter mate would already fit within
                // this iteration's depth). Stopping avoids reporting depth 256
                // for a trivial mate.
                if (IsMateScore(score) && depth >= Mate - Math.Abs(score))
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped mid-iteration — keep the last completed iteration's result.
            completedNormally = false;
        }

        best.Elapsed = sw.Elapsed;
        best.BestMove = bestMove != default ? bestMove : FindFallbackMove(pos);
        best.Score = bestScore == -Infinity ? 0 : bestScore;
        best.Nodes = nodes;
        best.SelDepth = _selDepth;
        best.RequestedDepth = limits.MaxDepth;
        best.CompletedDepth = completedDepth;
        best.CompletedNormally = completedNormally;
        best.TTHits = _ttHits;
        best.BetaCutoffs = _betaCutoffs;
        best.QSearchNodes = _qSearchNodes;
        best.Status = completedNormally ? "Completed" : "Interrupted";
        return best;
    }

    /// <summary>
    /// Record the deepest ply reached by any search line, including quiescence
    /// and check extensions. This is the UCI <c>seldepth</c> value.
    /// </summary>
    internal static void RecordPly(int ply)
    {
        int current = Volatile.Read(ref _selDepth);
        while (ply > current)
        {
            int observed = Interlocked.CompareExchange(ref _selDepth, ply, current);
            if (observed == current)
                break;
            current = observed;
        }
    }

    private static List<ulong> BuildRepetition(IReadOnlyList<ulong>? gameHistory, Position pos)
    {
        var repetition = new List<ulong>(gameHistory?.Count + 1 ?? 1);
        if (gameHistory is not null)
        {
            for (int i = 0; i < gameHistory.Count; i++)
                repetition.Add(gameHistory[i]);
        }

        if (repetition.Count == 0 || repetition[^1] != pos.Hash)
            repetition.Add(pos.Hash);

        return repetition;
    }

    private static Move FindFallbackMove(Position pos)
    {
        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);
        return n > 0 ? moves[0] : default;
    }

    /// <summary>
    /// Reconstruct a principal variation by walking the best moves stored in the
    /// transposition table. Entries are validated against legal move generation
    /// so a stale or colliding entry can never emit an illegal PV.
    /// </summary>
    private static string BuildPrincipalVariation(Position root, Move bestMove)
    {
        if (bestMove == default)
            return "";

        var pv = new List<Move>(16);
        Position walk = root.Clone();
        Move move = bestMove;
        ulong startKey = walk.Hash;

        for (int ply = 0; ply < 32 && move != default; ply++)
        {
            if (!IsLegal(walk, move))
                break;

            pv.Add(move);
            walk.MakeMove(move);

            if (walk.Hash == startKey || !Table.TryProbe(walk.Hash, 0, out var entry))
                break;

            move = entry.BestMove;
        }

        if (pv.Count == 0)
            return "";

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < pv.Count; i++)
        {
            if (i > 0)
                sb.Append(' ');
            sb.Append(pv[i].ToUci());
        }
        return sb.ToString();
    }

    private static bool IsLegal(Position pos, Move move)
    {
        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);
        for (int i = 0; i < n; i++)
        {
            if (moves[i] == move)
                return true;
        }
        return false;
    }

    private static bool IsRepetitionDraw(List<ulong> repetition, int gameHistoryCount, int halfmoveClock)
    {
        if (repetition.Count == 0)
            return false;

        ulong key = repetition[^1];
        int count = 0;
        int lastPreviousIndex = -1;

        // Without an irreversible move in between, no earlier position can match.
        // Limiting the scan by the halfmove clock keeps repetition detection cheap
        // in long games while preserving correctness.
        int start = Math.Max(0, repetition.Count - 1 - halfmoveClock);

        for (int i = start; i < repetition.Count; i++)
        {
            if (repetition[i] != key)
                continue;

            count++;
            if (i < repetition.Count - 1)
                lastPreviousIndex = i;
        }

        // Threefold across the whole game.
        if (count >= 3)
            return true;

        // A twofold repetition inside the current search line is treated as a
        // draw to avoid search oscillations. Repetitions wholly in the game
        // history require the third occurrence.
        return count >= 2 && lastPreviousIndex >= gameHistoryCount;
    }

    /// <summary>Whether the side to move has any non-pawn material (for null-move pruning safety).</summary>
    private static bool HasNonPawnMaterial(Position pos)
    {
        return pos.Pieces[(int)Piece.WhiteKnight] != 0 ||
               pos.Pieces[(int)Piece.WhiteBishop] != 0 ||
               pos.Pieces[(int)Piece.WhiteRook] != 0 ||
               pos.Pieces[(int)Piece.WhiteQueen] != 0 ||
               pos.Pieces[(int)Piece.BlackKnight] != 0 ||
               pos.Pieces[(int)Piece.BlackBishop] != 0 ||
               pos.Pieces[(int)Piece.BlackRook] != 0 ||
               pos.Pieces[(int)Piece.BlackQueen] != 0;
    }

    internal static bool IsInsufficientMaterial(Position pos)
    {
        if (pos.Pieces[(int)Piece.WhitePawn] != 0 || pos.Pieces[(int)Piece.BlackPawn] != 0 ||
            pos.Pieces[(int)Piece.WhiteRook] != 0 || pos.Pieces[(int)Piece.BlackRook] != 0 ||
            pos.Pieces[(int)Piece.WhiteQueen] != 0 || pos.Pieces[(int)Piece.BlackQueen] != 0)
            return false;

        int whiteKnights = BitOperations.PopCount(pos.Pieces[(int)Piece.WhiteKnight]);
        int blackKnights = BitOperations.PopCount(pos.Pieces[(int)Piece.BlackKnight]);
        int whiteBishops = BitOperations.PopCount(pos.Pieces[(int)Piece.WhiteBishop]);
        int blackBishops = BitOperations.PopCount(pos.Pieces[(int)Piece.BlackBishop]);

        int minorCount = whiteKnights + blackKnights + whiteBishops + blackBishops;

        // K vs K, K+minor vs K.
        if (minorCount <= 1)
            return true;

        // K+B vs K+B with both bishops on the same color complex.
        if (minorCount == 2 && whiteKnights == 0 && blackKnights == 0 &&
            whiteBishops == 1 && blackBishops == 1)
        {
            int wb = BitOperations.TrailingZeroCount(pos.Pieces[(int)Piece.WhiteBishop]);
            int bb = BitOperations.TrailingZeroCount(pos.Pieces[(int)Piece.BlackBishop]);
            bool wbDark = ((wb >> 3) + (wb & 7)) % 2 != 0;
            bool bbDark = ((bb >> 3) + (bb & 7)) % 2 != 0;
            return wbDark == bbDark;
        }

        return false;
    }

    /// <summary>
    /// Fixed-depth search with no time limit (backwards-compatible entry point).
    /// Probes the opening book first if one is supplied.
    /// </summary>
    public static Move BestMove(Position pos, int depth, OpeningBook? book = null)
    {
        if (book is not null)
        {
            var probe = book.Probe(pos);
            if (probe.HasValue)
                return probe.Value.move;
        }

        var limits = SearchLimits.Depth(depth);
        var result = Think(pos, limits);
        return result.BestMove;
    }

    /// <summary>
    /// Fixed-depth negamax search score for the side to move (no time limit).
    /// </summary>
    public static int SearchPosition(Position pos, int depth)
    {
        // SearchLimits.Depth clears the table so fixed-depth results do not
        // depend on a previous search; timed searches keep it across moves.
        var limits = SearchLimits.Depth(depth);
        return Think(pos, limits).Score;
    }

    private static void CheckTime(Stopwatch sw, SearchLimits limits)
    {
        limits.Token.ThrowIfCancellationRequested();

        if (limits.HardLimit is TimeSpan hard && sw.Elapsed >= hard)
            throw new OperationCanceledException("hard time limit reached");
    }
}

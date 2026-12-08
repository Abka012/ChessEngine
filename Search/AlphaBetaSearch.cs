using System.Diagnostics;
using System.Threading;

public static class AlphaBetaSearch
{
    private const int Infinity = 1_000_000;
    private const int Mate = 990_000;          // scores near this are mates
    private const int MateThreshold = Infinity - Mate;

    private const int MaxQuiescenceDepth = 8;  // safety cap to avoid endless captures

    // MVV-LVA piece values.
    private static readonly int[] PieceValue = { 100, 320, 330, 500, 900, 0 }; // P, N, B, R, Q, K

    internal static TranspositionTable Table = new(1 << 20);

    /// <summary>Resize the transposition table (used by UCI setoption name Hash).</summary>
    public static void SetHashMebibytes(int mebibytes)
    {
        int bytes = mebibytes * 1024 * 1024;
        int entries = Math.Max(1 << 10, bytes / 32);
        Table = new TranspositionTable(entries);
    }

    // Killer moves (two slots per ply) and history table for quiet-move ordering.
    private static readonly int[][] Killers = new int[2][];
    private static readonly int[] History = new int[12 * 64]; // [piece][square]

    static AlphaBetaSearch()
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
        Table.Clear();
        Array.Clear(History, 0, History.Length);
        for (int i = 0; i < Killers.Length; i++)
            Array.Clear(Killers[i], 0, Killers[i].Length);

        var sw = Stopwatch.StartNew();
        long nodes = 0;

        SearchResult best = new();
        Move bestMove = default;
        int bestScore = -Infinity;

        // Depth 0 means quiescence only.
        if (limits.MaxDepth <= 0)
        {
            int score = Quiescence(pos, -Infinity, Infinity, 0, 0, ref nodes, limits, sw);
            var result = new SearchResult
            {
                Elapsed = sw.Elapsed,
                BestMove = default,
                Score = score,
                Depth = 0,
                Nodes = nodes,
            };
            onIteration?.Invoke(result);
            return result;
        }

        try
        {
            for (int depth = 1; depth <= limits.MaxDepth; depth++)
            {
                CheckTime(sw, limits);

                int score = SearchRoot(pos, depth, limits, ref nodes, sw, out Move iterationBest);

                bestMove = iterationBest;
                bestScore = score;
                var result = new SearchResult
                {
                    BestMove = iterationBest,
                    Score = score,
                    Depth = depth,
                    Nodes = nodes,
                };
                onIteration?.Invoke(result);
                best.BestMove = iterationBest;
                best.Score = score;
                best.Depth = depth;
                best.Nodes = nodes;
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped mid-iteration — keep the last completed iteration's result.
        }

        best.Elapsed = sw.Elapsed;
        best.BestMove = bestMove;
        best.Score = bestScore;
        return best;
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
    public static int Search(Position pos, int depth)
    {
        var limits = SearchLimits.Depth(depth);
        return Think(pos, limits).Score;
    }

    private static void CheckTime(Stopwatch sw, SearchLimits limits)
    {
        limits.Token.ThrowIfCancellationRequested();

        if (limits.HardLimit is TimeSpan hard && sw.Elapsed >= hard)
            throw new OperationCanceledException("hard time limit reached");
    }

    private static int SearchRoot(
        Position pos,
        int depth,
        SearchLimits limits,
        ref long nodes,
        Stopwatch sw,
        out Move bestMove)
    {
        Span<Move> movesSpan = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, movesSpan);
        if (n == 0)
        {
            bestMove = default;
            return 0; // stalemate
        }

        // Copy to an array so the parallel workers can index it without capturing a ref struct.
        Move[] moves = movesSpan.ToArray();

        Move ttMove = default;
        ulong key = pos.Hash;
        if (Table.TryProbe(key, depth, out var entry))
            ttMove = entry.BestMove;

        bool parallel = limits.Threads > 1 && n > 1;

        int bestScore = -Infinity;
        bestMove = moves[0];
        int alpha = -Infinity;

        if (parallel)
        {
            // Each root move gets a full window; results combined afterwards.
            // Correct and simple; internal searches still prune fully.
            var results = new (Move Move, int Score)[n];
            long[] threadNodes = new long[n];

            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = limits.Threads }, i =>
            {
                limits.Token.ThrowIfCancellationRequested();
                Move move = moves[i];
                Position myPos = pos.Clone();
                myPos.MakeMove(move);
                int score;
                long tn = 0;
                try
                {
                    score = -Negamax(myPos, -Infinity, Infinity, depth - 1, 1, ref tn, limits, sw);
                }
                finally
                {
                    // myPos is discarded; no need to unmake.
                }
                threadNodes[i] = tn;
                results[i] = (move, score);
            });

            for (int i = 0; i < n; i++)
            {
                nodes += threadNodes[i];
                if (results[i].Score > bestScore)
                {
                    bestScore = results[i].Score;
                    bestMove = results[i].Move;
                }
            }
        }
        else
        {
            for (int i = 0; i < n; i++)
            {
                // Move the TT move to the front.
                if (ttMove != default && moves[i] != ttMove)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        if (moves[j] == ttMove)
                        {
                            (moves[i], moves[j]) = (moves[j], moves[i]);
                            break;
                        }
                    }
                }

                Move move = moves[i];
                pos.MakeMove(move);
                int score = -Negamax(pos, -Infinity, -alpha, depth - 1, 1, ref nodes, limits, sw);
                pos.UnmakeMove(move);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMove = move;
                }
                if (score > alpha)
                    alpha = score;
            }
        }

        return bestScore;
    }

    private static int Negamax(
        Position pos,
        int alpha,
        int beta,
        int depthLeft,
        int ply,
        ref long nodes,
        SearchLimits limits,
        Stopwatch sw)
    {
        limits.Token.ThrowIfCancellationRequested();

        if ((nodes & 2047) == 0)
        {
            nodes++;
            CheckTime(sw, limits);
            if (nodes > limits.MaxNodes)
                throw new OperationCanceledException("node limit reached");
        }
        else
        {
            nodes++;
        }

        // Mate-distance pruning bounds.
        if (alpha <= -Mate + ply) alpha = -Mate + ply;
        if (beta >= Mate - ply) beta = Mate - ply;
        if (alpha >= beta) return alpha;

        // Transposition table probe.
        ulong key = pos.Hash;
        Move ttMove = default;
        int ttValue = 0;
        if (Table.TryProbe(key, depthLeft, out var entry))
        {
            ttMove = entry.BestMove;
            ttValue = entry.Score;
            switch (entry.Bound)
            {
                case BoundType.Exact: return ttValue;
                case BoundType.LowerBound: alpha = Math.Max(alpha, ttValue); break;
                case BoundType.UpperBound: beta = Math.Min(beta, ttValue); break;
            }
            if (alpha >= beta) return ttValue;
        }

        if (depthLeft <= 0)
            return Quiescence(pos, alpha, beta, ply, 0, ref nodes, limits, sw);

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        // Terminal node.
        if (n == 0)
        {
            bool inCheck = Legality.IsInCheck(pos);
            return inCheck ? -(Mate - ply) : 0;
        }

        int originalAlpha = alpha;

        // Score moves for ordering.
        Span<int> scores = stackalloc int[256];
        for (int i = 0; i < n; i++)
            scores[i] = ScoreMove(pos, moves[i], ttMove, ply);

        int bestScore = -Infinity;
        Move bestMove = moves[0];

        for (int i = 0; i < n; i++)
        {
            // Selection sort: pick the highest-scoring unsearched move.
            int bestIndex = i;
            int bestMoveScore = scores[i];
            for (int j = i + 1; j < n; j++)
            {
                if (scores[j] > bestMoveScore)
                {
                    bestMoveScore = scores[j];
                    bestIndex = j;
                }
            }
            // Swap moves and scores so the chosen move lands at index i.
            (moves[i], moves[bestIndex]) = (moves[bestIndex], moves[i]);
            (scores[i], scores[bestIndex]) = (scores[bestIndex], scores[i]);

            Move move = moves[i];

            pos.MakeMove(move);

            int score;
            if (i == 0)
            {
                score = -Negamax(pos, -beta, -alpha, depthLeft - 1, ply + 1, ref nodes, limits, sw);
            }
            else
            {
                // Principal variation search: null window first.
                score = -Negamax(pos, -alpha - 1, -alpha, depthLeft - 1, ply + 1, ref nodes, limits, sw);
                if (score > alpha && score < beta)
                    score = -Negamax(pos, -beta, -alpha, depthLeft - 1, ply + 1, ref nodes, limits, sw);
            }

            pos.UnmakeMove(move);

            if (score > bestScore)
            {
                bestScore = score;
                bestMove = move;
            }
            if (score > alpha)
                alpha = score;

            if (score >= beta)
            {
                // Fail-high: record killer / history and cut off.
                if (!move.IsCapture)
                {
                    int key2 = move.From * 64 + move.To;
                    Killers[1][ply] = Killers[0][ply];
                    Killers[0][ply] = key2;
                    int piece = (int)pos.Squares[move.From]; // restored by UnmakeMove
                    History[piece * 64 + move.To] += depthLeft * depthLeft;
                }
                break;
            }
        }

        // Store in TT.
        BoundType bound;
        if (bestScore >= beta)
            bound = BoundType.LowerBound;
        else if (bestScore <= originalAlpha)
            bound = BoundType.UpperBound;
        else
            bound = BoundType.Exact;
        Table.Store(key, depthLeft, bestScore, bound, bestMove);

        return bestScore;
    }

    private static int Quiescence(
        Position pos,
        int alpha,
        int beta,
        int ply,
        int qDepth,
        ref long nodes,
        SearchLimits limits,
        Stopwatch sw)
    {
        limits.Token.ThrowIfCancellationRequested();

        if ((nodes & 2047) == 0)
        {
            nodes++;
            CheckTime(sw, limits);
            if (nodes > limits.MaxNodes)
                throw new OperationCanceledException("node limit reached");
        }
        else
        {
            nodes++;
        }

        int standPat = Evaluator.Evaluate(pos);

        bool inCheck = Legality.IsInCheck(pos);

        if (!inCheck)
        {
            if (standPat >= beta)
                return standPat;
            if (standPat > alpha)
                alpha = standPat;
        }

        int bestValue = inCheck ? -Infinity : standPat;

        if (qDepth >= MaxQuiescenceDepth)
            return bestValue;

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        // Terminal check (rare in quiescence but safe).
        if (n == 0)
        {
            return inCheck ? -(Mate - ply) : standPat;
        }

        Move ttMove = default;
        ulong qKey = pos.Hash;
        if (Table.TryProbe(qKey, 0, out var entry))
            ttMove = entry.BestMove;

        Span<int> scores = stackalloc int[256];
        Span<bool> valid = stackalloc bool[256];
        int validCount = 0;
        for (int i = 0; i < n; i++)
        {
            Move m = moves[i];
            bool captureOrPromo = m.IsCapture || m.IsPromotion;
            if (!inCheck && !captureOrPromo)
                continue;
            scores[i] = ScoreMove(pos, m, ttMove, ply);
            valid[i] = true;
            validCount++;
        }

        if (validCount == 0)
            return bestValue;

        for (int i = 0; i < n; i++)
        {
            // Find highest-scoring valid unsearched move.
            int bestIndex = -1;
            int bestMoveScore = -Infinity;
            for (int j = i; j < n; j++)
            {
                if (valid[j] && scores[j] > bestMoveScore)
                {
                    bestMoveScore = scores[j];
                    bestIndex = j;
                }
            }
            if (bestIndex < 0)
                break;

            valid[bestIndex] = false;
            (moves[i], moves[bestIndex]) = (moves[bestIndex], moves[i]);
            (scores[i], scores[bestIndex]) = (scores[bestIndex], scores[i]);

            Move move = moves[i];

            pos.MakeMove(move);
            int score = -Quiescence(pos, -beta, -alpha, ply + 1, qDepth + 1, ref nodes, limits, sw);
            pos.UnmakeMove(move);

            if (score > bestValue)
                bestValue = score;
            if (score > alpha)
                alpha = score;
            if (bestValue >= beta)
                break;
        }

        return bestValue;
    }

    private static int ScoreMove(Position pos, Move move, Move ttMove, int ply)
    {
        if (move == ttMove)
            return 10_000_000;

        int score = 0;

        if (move.IsCapture)
        {
            Piece captured = pos.Squares[move.To];
            if (move.IsEnPassant)
                captured = pos.WhiteToMove ? Piece.BlackPawn : Piece.WhitePawn;
            int victimKind = (int)captured % 6;
            int attackerKind = (int)(pos.Squares[move.From]) % 6;
            // MVV-LVA: most valuable victim, least valuable attacker first.
            score = 1_000_000 + PieceValue[victimKind] * 16 - PieceValue[attackerKind];
        }
        else if (move.IsPromotion)
        {
            score = 900_000 + move.PromotionPieceIndex * 1000;
        }
        else
        {
            // Quiet moves: killers first, then history.
            int key = move.From * 64 + move.To;
            if (Killers[0][ply] == key)
                score = 500_000;
            else if (Killers[1][ply] == key)
                score = 400_000;
            else
            {
                int piece = (int)pos.Squares[move.From];
                score = History[piece * 64 + move.To];
            }
        }

        return score;
    }
}

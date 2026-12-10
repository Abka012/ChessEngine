using System.Diagnostics;
using System.Numerics;
using System.Threading.Tasks;

public static partial class Search
{
    private static int SearchRoot(
        Position pos,
        int depth,
        int alpha,
        int beta,
        SearchLimits limits,
        ref long nodes,
        Stopwatch sw,
        out Move bestMove,
        List<ulong> repetition,
        int gameHistoryCount)
    {
        Span<Move> movesSpan = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, movesSpan);
        if (n == 0)
        {
            bestMove = default;
            return Legality.IsInCheck(pos) ? -(Mate - 0) : 0;
        }

        // Copy to an array so the parallel workers can index it without capturing a ref struct.
        Move[] moves = movesSpan.ToArray();

        if (pos.HalfmoveClock >= 100 || IsInsufficientMaterial(pos) ||
            IsRepetitionDraw(repetition, gameHistoryCount, pos.HalfmoveClock))
        {
            bestMove = moves[0];
            return 0;
        }

        Move ttMove = default;
        ulong key = pos.Hash;
        // Use the best move from any stored depth; the score itself is not used
        // at the root, but the move is the most important ordering hint.
        if (Table.TryProbe(key, out var entry))
            ttMove = entry.BestMove;

        int originalAlpha = alpha;
        bool parallel = limits.Threads > 1 && n > 1;

        int bestScore = -Infinity;
        bestMove = moves[0];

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
                var workerHistory = new List<ulong>(repetition) { myPos.Hash };
                int score;
                long tn = 0;
                try
                {
                    score = -Negamax(myPos, -Infinity, Infinity, depth - 1, 1, ref tn, limits, sw,
                        workerHistory, gameHistoryCount);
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
                int score;
                if (i == 0)
                {
                    score = SearchChild(pos, move, alpha, beta, depth - 1, 1,
                        ref nodes, limits, sw, repetition, gameHistoryCount);
                }
                else
                {
                    // Principal variation search at the root.
                    score = SearchChild(pos, move, alpha, alpha + 1, depth - 1, 1,
                        ref nodes, limits, sw, repetition, gameHistoryCount);
                    if (score > alpha && score < beta)
                    {
                        score = SearchChild(pos, move, alpha, beta, depth - 1, 1,
                            ref nodes, limits, sw, repetition, gameHistoryCount);
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMove = move;
                }
                if (score > alpha)
                    alpha = score;
                if (bestScore >= beta)
                    break;
            }
        }

        // Keep the root entry so PV extraction and the next iteration can use it.
        // The root is updated only after a completed search.
        if (bestScore != -Infinity && bestMove != default)
        {
            BoundType bound = bestScore >= beta ? BoundType.LowerBound
                            : bestScore <= originalAlpha ? BoundType.UpperBound
                            : BoundType.Exact;
            Table.Store(key, depth, ScoreToTT(bestScore, 0), bound, bestMove);
        }

        return bestScore;
    }

    private static int SearchChild(
        Position pos,
        Move move,
        int alpha,
        int beta,
        int depthLeft,
        int ply,
        ref long nodes,
        SearchLimits limits,
        Stopwatch sw,
        List<ulong> repetition,
        int gameHistoryCount)
    {
        pos.MakeMove(move);
        repetition.Add(pos.Hash);
        try
        {
            return -Negamax(pos, -beta, -alpha, depthLeft, ply, ref nodes, limits, sw,
                repetition, gameHistoryCount);
        }
        finally
        {
            repetition.RemoveAt(repetition.Count - 1);
            pos.UnmakeMove(move);
        }
    }
}

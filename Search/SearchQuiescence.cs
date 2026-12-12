using System.Diagnostics;
using System.Numerics;

public static partial class Search
{
    private static int Quiescence(
        Position pos,
        int alpha,
        int beta,
        int ply,
        int qDepth,
        ref long nodes,
        SearchLimits limits,
        Stopwatch sw,
        List<ulong> repetition,
        int gameHistoryCount)
    {
        RecordPly(ply);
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

        // Track quiescence-only nodes separately for statistics.
        _qSearchNodes++;

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);
        bool inCheck = Legality.IsInCheck(pos);

        // Terminal positions take precedence over draw claims.
        if (n == 0)
            return inCheck ? -(Mate - ply) : 0;

        if (pos.HalfmoveClock >= 100 || IsInsufficientMaterial(pos) ||
            IsRepetitionDraw(repetition, gameHistoryCount, pos.HalfmoveClock))
            return 0;

        int standPat = Evaluator.Evaluate(pos);

        if (!inCheck)
        {
            if (standPat >= beta)
                return standPat;
            if (standPat > alpha)
                alpha = standPat;
        }

        int bestValue = inCheck ? -Infinity : standPat;

        if (qDepth >= MaxQuiescenceDepth)
        {
            // Never return -Infinity here: being in check at the horizon is not
            // the same as being checkmated.
            return inCheck ? Evaluator.Evaluate(pos) : bestValue;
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
            repetition.Add(pos.Hash);
            int score;
            try
            {
                score = -Quiescence(pos, -beta, -alpha, ply + 1, qDepth + 1,
                    ref nodes, limits, sw, repetition, gameHistoryCount);
            }
            finally
            {
                repetition.RemoveAt(repetition.Count - 1);
                pos.UnmakeMove(move);
            }

            if (score > bestValue)
                bestValue = score;
            if (score > alpha)
                alpha = score;
            if (bestValue >= beta)
                break;
        }

        return bestValue;
    }
}

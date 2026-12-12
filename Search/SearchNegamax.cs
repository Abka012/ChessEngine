using System.Diagnostics;
using System.Numerics;

public static partial class Search
{
    private static int Negamax(
        Position pos,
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

        if (IsInsufficientMaterial(pos) ||
            IsRepetitionDraw(repetition, gameHistoryCount, pos.HalfmoveClock))
            return 0;

        if (pos.HalfmoveClock >= 100)
        {
            // Checkmate takes precedence over the fifty-move claim.
            if (Legality.IsInCheck(pos))
            {
                Span<Move> drawMoves = stackalloc Move[256];
                if (LegalMoveGenerator.Generate(pos, drawMoves) == 0)
                    return -(Mate - ply);
            }
            return 0;
        }

        // Mate-distance pruning bounds.
        if (alpha <= -Mate + ply) alpha = -Mate + ply;
        if (beta >= Mate - ply) beta = Mate - ply;
        if (alpha >= beta) return alpha;

        // Transposition table probe.
        ulong key = pos.Hash;
        Move ttMove = default;
        int ttValue = 0;
        if (Table.TryProbe(key, out var entry))
        {
            _ttHits++;
            ttMove = entry.BestMove;

            // A shallower entry is still useful for move ordering, but its score
            // cannot prove anything about the deeper search we are doing now.
            if (entry.Depth >= depthLeft)
            {
                ttValue = ScoreFromTT(entry.Score, ply);
                switch (entry.Bound)
                {
                    case BoundType.Exact: return ttValue;
                    case BoundType.LowerBound: alpha = Math.Max(alpha, ttValue); break;
                    case BoundType.UpperBound: beta = Math.Min(beta, ttValue); break;
                }
                if (alpha >= beta) return ttValue;
            }
        }

        if (depthLeft <= 0)
            return Quiescence(pos, alpha, beta, ply, 0, ref nodes, limits, sw,
                repetition, gameHistoryCount);

        bool inCheck = Legality.IsInCheck(pos);

        // Null-move pruning: if passing the move still beats beta, the position
        // is so good that a real move is very likely to fail high as well.
        // Skip it in check and when the side to move has only pawns/king.
        if (!inCheck && depthLeft >= 3 &&
            beta < MateScoreThreshold && beta > -MateScoreThreshold &&
            HasNonPawnMaterial(pos))
        {
            int reduction = 2 + depthLeft / 6;
            pos.MakeNullMove();
            int nullScore;
            try
            {
                var nullRepetition = new List<ulong>(1) { pos.Hash };
                nullScore = -Negamax(pos, -beta, -beta + 1, depthLeft - 1 - reduction,
                    ply + 1, ref nodes, limits, sw, nullRepetition, nullRepetition.Count);
            }
            finally
            {
                pos.UnmakeNullMove();
            }

            if (nullScore >= beta)
                return nullScore >= MateScoreThreshold ? beta : nullScore;
        }

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        // Terminal node.
        if (n == 0)
            return inCheck ? -(Mate - ply) : 0;

        // Check extension: do not leave a checking line at the horizon. The ply
        // cap prevents pathological check sequences from exhausting the stack.
        if (inCheck && ply < MaxSearchPly)
            depthLeft++;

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

            int score;
            if (i == 0)
            {
                score = SearchChild(pos, move, alpha, beta, depthLeft - 1, ply + 1,
                    ref nodes, limits, sw, repetition, gameHistoryCount);
            }
            else
            {
                // Late move reductions: quiet moves late in the ordering get a
                // shallower first search. If they beat alpha, re-search at full
                // depth with the full window.
                int reduction = 0;
                if (!inCheck && depthLeft >= 3 && i >= 3 &&
                    !move.IsCapture && !move.IsPromotion && move != ttMove)
                {
                    reduction = 1;
                    if (i >= 6) reduction++;
                    if (depthLeft >= 8) reduction++;
                }

                score = SearchChild(pos, move, alpha, alpha + 1,
                    depthLeft - 1 - reduction, ply + 1,
                    ref nodes, limits, sw, repetition, gameHistoryCount);

                if (score > alpha && reduction > 0)
                {
                    score = SearchChild(pos, move, alpha, beta, depthLeft - 1, ply + 1,
                        ref nodes, limits, sw, repetition, gameHistoryCount);
                }
                else if (score > alpha && score < beta)
                {
                    // Principal variation search: re-search when the null
                    // window raised alpha.
                    score = SearchChild(pos, move, alpha, beta, depthLeft - 1, ply + 1,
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

            if (score >= beta)
            {
                // Fail-high: record killer / history and cut off.
                _betaCutoffs++;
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
        Table.Store(key, depthLeft, ScoreToTT(bestScore, ply), bound, bestMove);

        return bestScore;
    }

    private static int ScoreToTT(int score, int ply)
    {
        if (score >= MateScoreThreshold)
            return score + ply;
        if (score <= -MateScoreThreshold)
            return score - ply;
        return score;
    }

    private static int ScoreFromTT(int score, int ply)
    {
        if (score >= MateScoreThreshold)
            return score - ply;
        if (score <= -MateScoreThreshold)
            return score + ply;
        return score;
    }
}

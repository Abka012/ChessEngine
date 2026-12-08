public static class AlphaBetaSearch
{
    private const int Infinity = 1_000_000;

    public static int Search(Position pos, int depth)
        => Negamax(pos, -Infinity, Infinity, depth);

    /// <summary>
    /// Picks the best move for the side to move.
    /// Probes the opening book first; falls back to a fixed-depth search.
    /// </summary>
    public static Move BestMove(Position pos, int depth, OpeningBook? book = null)
    {
        // Opening book takes priority.
        if (book is not null)
        {
            var probe = book.Probe(pos);
            if (probe.HasValue)
                return probe.Value.move;
        }

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        if (n == 0)
            return default;

        Move bestMove = moves[0];
        int bestScore = -Infinity;
        int alpha = -Infinity;
        int beta = Infinity;

        for (int i = 0; i < n; i++)
        {
            Move move = moves[i];

            pos.MakeMove(move);

            int score = -Negamax(pos, -beta, -alpha, depth - 1);

            pos.UnmakeMove(move);

            if (score > bestScore)
            {
                bestScore = score;
                bestMove = move;

                if (score > alpha)
                    alpha = score;
            }
        }

        return bestMove;
    }

    private static int Negamax(Position pos, int alpha, int beta, int depthLeft)
    {
        if (depthLeft == 0)
            return Quiescence(pos, alpha, beta);

        int bestValue = -Infinity;

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        for (int i = 0; i < n; i++)
        {
            Move move = moves[i];

            pos.MakeMove(move);

            int score = -Negamax(pos, -beta, -alpha, depthLeft - 1);

            pos.UnmakeMove(move);

            if (score > bestValue)
            {
                bestValue = score;

                if (score > alpha)
                    alpha = score;
            }

            if (score >= beta)
                return score; // Beta cutoff
        }

        return bestValue;
    }

    private static int Quiescence(Position pos, int alpha, int beta)
    {
        int standPat = Evaluator.Evaluate(pos);

        // Stand pat
        if (standPat >= beta)
            return standPat;

        if (standPat > alpha)
            alpha = standPat;

        int bestValue = standPat;

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        for (int i = 0; i < n; i++)
        {
            Move move = moves[i];

            if (!move.IsCapture && !move.IsPromotion)
                continue;

            pos.MakeMove(move);

            int score = -Quiescence(pos, -beta, -alpha);

            pos.UnmakeMove(move);

            if (score > bestValue)
            {
                bestValue = score;

                if (score > alpha)
                    alpha = score;
            }

            if (bestValue >= beta)
                break;
        }

        return bestValue;
    }

}

using System.Numerics;

public static class AlphaBetaSearch
{
    private const int Infinity = 1_000_000;

    private static readonly int[] PieceValues =
    {
        100, 320, 330, 500, 900, 0,   // white: pawn, knight, bishop, rook, queen, king
        100, 320, 330, 500, 900, 0,   // black: pawn, knight, bishop, rook, queen, king
    };

    public static int Search(Position pos, int depth)
        => pos.WhiteToMove
            ? AlphaBetaMax(pos, -Infinity, Infinity, depth)
            : AlphaBetaMin(pos, -Infinity, Infinity, depth);

    private static int AlphaBetaMax(Position pos, int alpha, int beta, int depthLeft)
    {
        if (depthLeft == 0)
            return Evaluate(pos);

        int bestValue = -Infinity;

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        for (int i = 0; i < n; i++)
        {
            Move move = moves[i];

            pos.MakeMove(move);

            int score = AlphaBetaMin(pos, alpha, beta, depthLeft - 1);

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

    private static int AlphaBetaMin(Position pos, int alpha, int beta, int depthLeft)
    {
        if (depthLeft == 0)
            return -Evaluate(pos);

        int bestValue = Infinity;

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        for (int i = 0; i < n; i++)
        {
            Move move = moves[i];

            pos.MakeMove(move);

            int score = AlphaBetaMax(pos, alpha, beta, depthLeft - 1);

            pos.UnmakeMove(move);

            if (score < bestValue)
            {
                bestValue = score;

                if (score < beta)
                    beta = score;
            }

            if (score <= alpha)
                return score; // Alpha cutoff
        }

        return bestValue;
    }

    // Returns the position evaluation in centipawns from the side-to-move's perspective.
    private static int Evaluate(Position pos)
    {
        int score = 0;

        for (int p = 0; p < 12; p++)
        {
            int count = BitOperations.PopCount(pos.Pieces[p]);
            score += (p < 6 ? 1 : -1) * PieceValues[p] * count;
        }

        return pos.WhiteToMove ? score : -score;
    }
}

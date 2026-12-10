using System.Numerics;

public static partial class Search
{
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

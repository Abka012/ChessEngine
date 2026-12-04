using System.Numerics;

public static class Perft
{
    static bool IsCastleLegal(Position pos, Move m)
    {
        int kingFrom = m.From;
        int kingTo   = m.To;
        int transit  = (kingFrom + kingTo) / 2;
        int opponent = pos.WhiteToMove ? 1 : 0;
    
        return !Attacks.IsAttackedBy(pos, kingFrom, opponent)
            && !Attacks.IsAttackedBy(pos, transit,  opponent)
            && !Attacks.IsAttackedBy(pos, kingTo,   opponent);
    }
    
    public static ulong Run(Position pos, int depth)
    {
        if (depth == 0) return 1UL;

        Span<Move> buf = stackalloc Move[256];
        int n = MoveGenerator.GeneratePseudoLegal(pos, buf);

        ulong nodes = 0;
        for (int i = 0; i < n; i++)
        {
            Move m = buf[i];
            if (m.IsCastle && !IsCastleLegal(pos, m))
                continue;
            pos.MakeMove(m);

            // Was our king (the side that just moved) left in check? If so, illegal.
            int ourKingSq = BitOperations.TrailingZeroCount(
                pos.WhiteToMove
                    ? pos.Pieces[(int)Piece.BlackKing]   // we = black if it's now white's turn
                    : pos.Pieces[(int)Piece.WhiteKing]);

            int opponent = pos.WhiteToMove ? 0 : 1;       // colour to move = who would attack us
            bool stillLegal = !Attacks.IsAttackedBy(pos, ourKingSq, opponent);

            if (stillLegal)
                nodes += Run(pos, depth - 1);

            pos.UnmakeMove(m);
        }

        return nodes;
    }
}
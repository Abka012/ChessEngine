public static class Perft
{
    public static ulong Run(Position position, int depth)
    {
        if (depth == 0) return 1UL;

        ulong nodes = 0UL;
        Move[] moves = MoveGenerator.GenerateMoves(position);

        for (int i = 0; i < moves.Length; i++)
        {
            position.MakeMove(moves[i]);
            nodes += Run(position, depth - 1);
            position.UnmakeMove(moves[i]);
        }

        return nodes;
    }
}
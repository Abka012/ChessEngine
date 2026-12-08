using System.Numerics;

public static partial class Evaluator
{
    internal const int MaxPhase = 24;

    public static int Evaluate(Position pos)
    {
        int mg = 0;
        int eg = 0;

        AddMaterialAndPst(pos, ref mg, ref eg);
        AddBishopPair(pos, ref mg, ref eg);
        AddMobility(pos, ref mg, ref eg);
        AddPawnStructure(pos, ref mg, ref eg);
        AddRookPlacement(pos, ref mg, ref eg);
        AddKingSafety(pos, ref mg, ref eg);
        AddPieceSafety(pos, ref mg, ref eg);
        AddKingShield(pos, ref mg, ref eg);
        AddHoles(pos, ref mg, ref eg);
        AddBackwardPawns(pos, ref mg, ref eg);
        AddKingAttack(pos, ref mg, ref eg);
        AddOutposts(pos, ref mg, ref eg);

        int phase = ComputePhase(pos);
        int score = (mg * phase + eg * (MaxPhase - phase)) / MaxPhase;

        return pos.WhiteToMove ? score : -score;
    }

    internal static int ComputePhase(Position pos)
    {
        int phase = 0;

        phase += BitOperations.PopCount(pos.Pieces[(int)Piece.WhiteKnight]);
        phase += BitOperations.PopCount(pos.Pieces[(int)Piece.BlackKnight]);
        phase += BitOperations.PopCount(pos.Pieces[(int)Piece.WhiteBishop]);
        phase += BitOperations.PopCount(pos.Pieces[(int)Piece.BlackBishop]);

        phase += 2 * BitOperations.PopCount(pos.Pieces[(int)Piece.WhiteRook]);
        phase += 2 * BitOperations.PopCount(pos.Pieces[(int)Piece.BlackRook]);

        phase += 4 * BitOperations.PopCount(pos.Pieces[(int)Piece.WhiteQueen]);
        phase += 4 * BitOperations.PopCount(pos.Pieces[(int)Piece.BlackQueen]);

        return Math.Clamp(phase, 0, MaxPhase);
    }

    internal static ulong FileMask(int file) => 0x0101010101010101UL << file;

    internal static ulong RanksAbove(int rank)
    {
        ulong mask = 0;
        for (int r = rank + 1; r < 8; r++)
            mask |= 0xFFUL << (r * 8);
        return mask;
    }

    internal static ulong RanksBelow(int rank)
    {
        ulong mask = 0;
        for (int r = 0; r < rank; r++)
            mask |= 0xFFUL << (r * 8);
        return mask;
    }
}

using System.Numerics;

/// <summary>
/// Tapered evaluation with separate middlegame (mg) and endgame (eg) scores,
/// blended by game phase. Score is returned from the side-to-move's perspective.
/// </summary>
public static partial class Evaluator
{
    /// <summary>Maximum phase value (all non-pawn pieces present).</summary>
    internal const int MaxPhase = 24;

    /// <summary>
    /// Evaluate the position from the side-to-move's perspective.
    /// Positive score favors the side to move.
    /// </summary>
    /// <param name="pos">Position to evaluate.</param>
    /// <returns>Centipawn score from the side-to-move's perspective.</returns>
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

    /// <summary>
    /// Compute the game phase (0 = endgame, MaxPhase = middlegame).
    /// Based on the number and type of non-pawn pieces on the board.
    /// </summary>
    /// <param name="pos">Position to compute phase for.</param>
    /// <returns>Phase value clamped to [0, MaxPhase].</returns>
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

public sealed class Position { }

public static class PositionExtensions
{
    public static void MakeMove  (this Position p, Move m) { }
    public static void UnmakeMove(this Position p, Move m) { }
}
/// <summary>
/// Helpers for deciding how a finished chess game is scored.
/// Result strings are standard PGN: "1-0" white win, "0-1" black win, "1/2-1/2" draw.
/// </summary>
internal static class GameOutcome
{
    /// <summary>True if the side to move is currently in check.</summary>
    public static bool IsInCheck(Position pos) => Legality.IsInCheck(pos);

    /// <summary>
    /// Returns the result string for a terminal position.
    /// The side to move has no legal moves:
    ///   - in check    -> it is checkmated, opponent wins ("0-1" if white to move, "1-0" if black)
    ///   - not in check -> stalemate ("1/2-1/2")
    /// </summary>
    public static string Result(Position pos, bool inCheck)
    {
        if (!inCheck)
            return "1/2-1/2";

        return pos.WhiteToMove ? "0-1" : "1-0";
    }

    /// <summary>Human-readable outcome from the perspective of the given player.</summary>
    public static string FromPlayerPerspective(string result, bool playerIsWhite)
    {
        return result switch
        {
            "1-0" => playerIsWhite ? "You win." : "You lose.",
            "0-1" => playerIsWhite ? "You lose." : "You win.",
            _     => "Draw.",
        };
    }
}

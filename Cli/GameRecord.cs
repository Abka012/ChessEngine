using ChessEngine.Pgn;

internal sealed record GameRecord(
    string WhiteName,
    string BlackName,
    string Result,
    List<string> UciMoves,
    string FinalFen);

internal static class GameRecordPrinter
{
    public static void Print(GameRecord record)
    {
        Console.WriteLine("\n=== Game Record ===");
        Console.WriteLine($"FEN: {record.FinalFen}");
        Console.WriteLine();

        try
        {
            Console.WriteLine(PgnWriter.WriteGame(
                record.WhiteName,
                record.BlackName,
                record.Result,
                record.UciMoves));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"PGN generation failed: {ex.Message}");
        }
    }
}

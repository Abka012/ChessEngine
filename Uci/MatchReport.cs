using System.Globalization;
using System.Text;

/// <summary>
/// Human-readable statistics output shared by the command-line match path and
/// the interactive match menu. Keeping formatting in one place prevents the
/// two front ends from drifting apart.
/// </summary>
internal static class MatchReport
{
    public static string FormatGameStatistics(MatchGameOutcome outcome)
    {
        SearchStatsSummary white = SearchStatsAccumulator.Summarize(
            outcome.MoveStats.Where(move => move.WhiteToMove));
        SearchStatsSummary black = SearchStatsAccumulator.Summarize(
            outcome.MoveStats.Where(move => !move.WhiteToMove));

        var sb = new StringBuilder();
        sb.Append(FormatSummary($"White stats ({outcome.WhiteName})", white));
        sb.AppendLine();
        sb.Append(FormatSummary($"Black stats ({outcome.BlackName})", black));
        return sb.ToString();
    }

    public static string FormatMatchStatistics(MatchResult result)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Match Search Statistics ===");
        sb.Append(FormatSummary(result.EngineAName, result.EngineAStats));
        sb.AppendLine();
        sb.Append(FormatSummary(result.EngineBName, result.EngineBStats));
        return sb.ToString();
    }

    public static void PrintMatchStatistics(MatchResult result)
    {
        Console.WriteLine();
        Console.Write(FormatMatchStatistics(result));
    }

    private static string FormatSummary(string label, SearchStatsSummary summary)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{label}:");

        string depth = summary.CompletedDepthMoves > 0
            ? summary.AverageCompletedDepth.ToString("F1", CultureInfo.InvariantCulture)
            : "n/a";
        string selDepth = summary.SelDepthAvailable
            ? $"{summary.AverageSelDepth.ToString("F1", CultureInfo.InvariantCulture)} " +
              $"(max {summary.MaxSelDepth.ToString(CultureInfo.InvariantCulture)})"
            : "n/a (not reported)";
        string averageNodes = summary.SearchedMoves > 0
            ? summary.AverageNodesPerMove.ToString("N0", CultureInfo.InvariantCulture)
            : "n/a";
        string averageTime = summary.SearchedMoves > 0
            ? summary.AverageSearchTimeMs.ToString("F1", CultureInfo.InvariantCulture)
            : "n/a";
        string nps = summary.SearchedMoves > 0
            ? summary.Nps.ToString("N0", CultureInfo.InvariantCulture)
            : "n/a";
        string ttHits = summary.TTHitsAvailable
            ? summary.TotalTTHits.ToString("N0", CultureInfo.InvariantCulture)
            : "n/a (not reported)";
        string statuses = summary.StatusCounts.Count > 0
            ? string.Join(", ", summary.StatusCounts
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => $"{pair.Key} {pair.Value}"))
            : "none";
        string bookMoves = summary.BookUsageKnown
            ? summary.BookMoves.ToString(CultureInfo.InvariantCulture)
            : summary.BookMoves > 0
                ? $"{summary.BookMoves.ToString(CultureInfo.InvariantCulture)} detected " +
                  "(usage not reported)"
                : "unknown (engine does not report book usage)";
        string reachedRequested = summary.RequestedDepthMoves > 0
            ? $"{summary.MovesReachingRequestedDepth}/{summary.RequestedDepthMoves}"
            : "n/a (no requested depth)";
        string belowRequested = summary.RequestedDepthMoves > 0
            ? $"{summary.RequestedDepthMoves - summary.MovesReachingRequestedDepth} " +
              "(mate proven early or interrupted)"
            : "n/a (no requested depth)";

        sb.AppendLine($"  Moves searched: {summary.CompletedDepthMoves}");
        sb.AppendLine($"  No completed depth: {summary.MovesWithoutCompletedDepth}");
        sb.AppendLine($"  Book moves: {bookMoves}");
        sb.AppendLine($"  Average depth: {depth}");
        sb.AppendLine($"  Reached requested depth: {reachedRequested}");
        sb.AppendLine($"  Below requested depth: {belowRequested}");
        sb.AppendLine($"  Average seldepth: {selDepth}");
        sb.AppendLine($"  Total nodes: {summary.TotalNodes.ToString("N0", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"  Average nodes/move: {averageNodes}");
        sb.AppendLine($"  Total search time: {summary.TotalSearchTimeMs.ToString("F1", CultureInfo.InvariantCulture)} ms");
        sb.AppendLine($"  Average search time/move: {averageTime} ms");
        sb.AppendLine($"  NPS: {nps}");
        sb.AppendLine($"  TT hits: {ttHits}");
        sb.AppendLine($"  Statuses: {statuses}");
        return sb.ToString();
    }
}

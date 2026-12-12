/// <summary>
/// UCI output helpers: sending info lines, bestmove, and raw text to stdout.
/// </summary>
public static partial class UciLoop
{
    private static Move FindFallbackMove(Position pos)
    {
        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);
        return n > 0 ? moves[0] : default;
    }

    private static void SendInfo(SearchResult r)
    {
        Send(FormatInfo(r));
    }

    /// <summary>
    /// Format a UCI <c>info</c> line. UCI time is integer milliseconds, so the
    /// fractional part must not be emitted (some GUIs reject or misparse it).
    /// </summary>
    internal static string FormatInfo(SearchResult r)
    {
        string score = Search.IsMateScore(r.Score)
            ? $"mate {Search.MateDistance(r.Score) * Math.Sign(r.Score)}"
            : $"cp {r.Score}";
        string pv = string.IsNullOrEmpty(r.PrincipalVariation) ? "" : $" pv {r.PrincipalVariation}";
        long nps = r.Elapsed.TotalSeconds > 0
            ? (long)(r.Nodes / r.Elapsed.TotalSeconds)
            : 0;
        long timeMs = Math.Max(0, (long)r.Elapsed.TotalMilliseconds);
        return $"info depth {r.Depth} seldepth {r.SelDepth} score {score} nodes {r.Nodes} " +
               $"time {timeMs} nps {nps} tbhits 0{pv}";
    }

    /// <summary>
    /// Print a human-readable search statistics block after bestmove.
    /// </summary>
    public static void SendSearchStatistics(SearchResult r)
    {
        long nps = r.Elapsed.TotalSeconds > 0
            ? (long)(r.Nodes / r.Elapsed.TotalSeconds)
            : 0;
        double npsDouble = r.Elapsed.TotalSeconds > 0
            ? r.Nodes / r.Elapsed.TotalSeconds
            : 0;

        Send("Search Statistics");
        Send("-----------------");
        Send($"Requested Depth: {r.RequestedDepth}");
        Send($"Completed Depth: {r.CompletedDepth}");
        Send($"Sel Depth: {r.SelDepth}");
        Send($"Best Move: {(r.BestMove == default ? "0000" : r.BestMove.ToUci())}");
        string score = Search.IsMateScore(r.Score)
            ? $"mate {Search.MateDistance(r.Score) * Math.Sign(r.Score)}"
            : $"cp {r.Score}";
        Send($"Evaluation: {score}");
        Send($"Nodes: {r.Nodes}");
        Send($"NPS: {nps:F0}");
        Send($"Time: {r.Elapsed.TotalMilliseconds:F2} ms");
        Send($"TT Hits: {r.TTHits}");
        Send($"Beta Cutoffs: {r.BetaCutoffs}");
        Send($"QSearch Nodes: {r.QSearchNodes}");
        Send($"Book Move: {(r.IsBookMove ? "Yes" : "No")}");
        Send($"Search Status: {r.Status}");
        Send("");
    }

    private static void SendBestMove(Move move)
    {
        string uci = move == default ? "0000" : move.ToUci();
        Send($"bestmove {uci}");
    }

    private static void Send(string text)
    {
        lock (_searchLock)
        {
            Console.Out.WriteLine(text);
            Console.Out.Flush();
        }
    }
}

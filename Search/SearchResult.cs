/// <summary>Result of a completed (or interrupted) search.</summary>
public sealed class SearchResult
{
    public Move BestMove { get; set; }
    public int Score { get; set; }
    public int Depth { get; set; }
    public long Nodes { get; set; }
    public TimeSpan Elapsed { get; set; }
    public string PrincipalVariation { get; set; } = "";
}

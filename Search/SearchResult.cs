/// <summary>Result of a completed (or interrupted) search.</summary>
public sealed class SearchResult
{
    public Move BestMove { get; set; }
    public int Score { get; set; }
    public int Depth { get; set; }

    /// <summary>
    /// Deepest ply reached including quiescence and extensions (UCI
    /// <c>seldepth</c>). Zero when the root was not searched (terminal/draw).
    /// </summary>
    public int SelDepth { get; set; }

    public long Nodes { get; set; }
    public TimeSpan Elapsed { get; set; }
    public string PrincipalVariation { get; set; } = "";

    /// <summary>The depth the caller asked for.</summary>
    public int RequestedDepth { get; set; }

    /// <summary>The deepest fully completed iteration.</summary>
    public int CompletedDepth { get; set; }

    /// <summary>Whether the search completed all requested iterations normally.</summary>
    public bool CompletedNormally { get; set; }

    /// <summary>Transposition table hits during the search.</summary>
    public long TTHits { get; set; }

    /// <summary>Beta cutoffs (fail-highs) during the search.</summary>
    public long BetaCutoffs { get; set; }

    /// <summary>Nodes searched in quiescence search only.</summary>
    public long QSearchNodes { get; set; }

    /// <summary>Whether the best move came from the opening book.</summary>
    public bool IsBookMove { get; set; }

    /// <summary>Human-readable status of the search.</summary>
    public string Status { get; set; } = "Completed";
}

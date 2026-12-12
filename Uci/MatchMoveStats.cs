/// <summary>
/// One search record from a match game. These records are retained for
/// diagnostics and are also the source for match-wide average statistics.
/// </summary>
public sealed class MatchMoveStats
{
    /// <summary>Full move number from the position before the move.</summary>
    public int MoveNumber { get; set; }

    /// <summary>Whether White made this move.</summary>
    public bool WhiteToMove { get; set; }

    public string Side => WhiteToMove ? "White" : "Black";

    /// <summary>Whether the mover was Engine A in the match configuration.</summary>
    public bool IsEngineA { get; set; }

    /// <summary>Engine name reported through UCI.</summary>
    public string EngineName { get; set; } = "";

    /// <summary>Played move in UCI notation.</summary>
    public string MoveUci { get; set; } = "";

    public int RequestedDepth { get; set; }
    public int CompletedDepth { get; set; }

    /// <summary>Deepest ply reached including quiescence (UCI seldepth), or 0 if unavailable.</summary>
    public int SelDepth { get; set; }

    public long Nodes { get; set; }

    /// <summary>Wall-clock time spent on the move, including UCI round trips.</summary>
    public double ElapsedMs { get; set; }

    /// <summary>Search time reported by the engine, when available.</summary>
    public double SearchTimeMs { get; set; }

    public long Nps { get; set; }
    public long TThits { get; set; }

    /// <summary>Whether the engine reported TT hits for this move.</summary>
    public bool TTHitsAvailable { get; set; }

    /// <summary>
    /// Whether the engine sent its post-search statistics block for this move.
    /// When false, book usage and TT hits are unknown rather than zero.
    /// </summary>
    public bool StatisticsBlockAvailable { get; set; }

    public string Status { get; set; } = "";

    /// <summary>Clock remaining before the move, or null outside clock mode.</summary>
    public int? ClockBeforeMs { get; set; }

    /// <summary>Clock remaining after the move, or null outside clock mode.</summary>
    public int? ClockAfterMs { get; set; }

    public bool IsBookMove { get; set; }

    /// <summary>Whether this move exceeded the mover's remaining clock.</summary>
    public bool Flagged { get; set; }
}

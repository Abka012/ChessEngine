namespace ChessEngine.OpeningBook;

/// <summary>
/// Configuration for Polyglot opening book selection.
/// </summary>
public sealed class BookOptions
{
    /// <summary>Whether the opening book is enabled.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Maximum ply at which the book is consulted. After this ply, the engine
    /// always falls back to search.
    /// </summary>
    public int MaxPly { get; set; } = 30;

    /// <summary>
    /// Selection variety: 0.0 = always highest-weight legal move, 1.0 = fully
    /// weighted random among all legal book moves. Intermediate values bias
    /// toward high weights while allowing alternatives.
    /// </summary>
    public double VarietyLevel { get; set; } = 0.3;

    /// <summary>Whether to use Polyglot move weights as selection frequencies.</summary>
    public bool WeightedSelection { get; set; } = true;

    /// <summary>Whether to avoid repeating recently used opening lines.</summary>
    public bool AvoidDuplicates { get; set; } = true;

    /// <summary>
    /// Optional seed for reproducible opening selection. Null means
    /// non-deterministic selection.
    /// </summary>
    public int? Seed { get; set; }

    /// <summary>Scope of opening-history tracking.</summary>
    public HistoryScope HistoryScope { get; set; } = HistoryScope.Match;
}

/// <summary>Scope of opening-history tracking.</summary>
public enum HistoryScope
{
    /// <summary>No opening history is tracked.</summary>
    None,

    /// <summary>Opening history is tracked for the duration of a match.</summary>
    Match,

    /// <summary>Opening history is tracked for the duration of a session.</summary>
    Session,
}

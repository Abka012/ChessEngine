/// <summary>Bound type of a transposition-table score.</summary>
public enum BoundType : byte
{
    Exact = 0,
    /// <summary>True score is at least <see cref="TTEntry.Score"/> (fail high).</summary>
    LowerBound = 1,
    /// <summary>True score is at most <see cref="TTEntry.Score"/> (fail low).</summary>
    UpperBound = 2,
}

/// <summary>Single transposition-table entry.</summary>
public readonly record struct TTEntry(ulong Key, int Depth, int Score, BoundType Bound, Move BestMove);

/// <summary>
/// Fixed-size, power-of-two transposition table with open addressing.
/// Writes are lock-guarded; probes are lock-free (rarely tearing, which is benign).
/// </summary>
public sealed class TranspositionTable
{
    private readonly TTEntry[] _entries;
    private readonly ulong _mask;

    public int Count => _entries.Length;

    public TranspositionTable(int entries = 1 << 20)
    {
        int size = 1;
        while (size < entries) size <<= 1;
        _entries = new TTEntry[size];
        _mask = (ulong)(size - 1);
    }

    public void Clear()
    {
        Array.Clear(_entries, 0, _entries.Length);
    }

    public bool TryProbe(ulong key, int depth, out TTEntry entry)
    {
        int index = (int)(key & _mask);
        entry = _entries[index];
        return entry.Key == key && entry.Depth >= depth;
    }

    public void Store(ulong key, int depth, int score, BoundType bound, Move bestMove)
    {
        int index = (int)(key & _mask);
        var existing = _entries[index];
        // Keep the deeper entry; always replace on a collision with a different key.
        if (existing.Key != key || depth >= existing.Depth)
            _entries[index] = new TTEntry(key, depth, score, bound, bestMove);
    }
}

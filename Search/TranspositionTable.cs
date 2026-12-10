using System.Threading;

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
///
/// Each slot is stored as two 64-bit words: the key and a packed, key-XORed
/// payload. Readers verify a checksum before using the payload, so a torn read
/// caused by a concurrent writer is rejected instead of corrupting the search.
/// The normal single-threaded search is unaffected by the atomics.
/// </summary>
public sealed class TranspositionTable
{
    private const int ScoreBias = 1_000_000;
    private const int DepthBits = 8;
    private const int ScoreBits = 22;
    private const ulong PayloadMask = (1UL << 48) - 1;

    private readonly ulong[] _keys;
    private readonly ulong[] _data;
    private readonly ulong _mask;

    public int Count => _keys.Length;

    public TranspositionTable(int entries = 1 << 20)
    {
        int size = 1;
        while (size < entries) size <<= 1;
        _keys = new ulong[size];
        _data = new ulong[size];
        _mask = (ulong)(size - 1);
    }

    public void Clear()
    {
        Array.Clear(_keys, 0, _keys.Length);
        Array.Clear(_data, 0, _data.Length);
    }

    /// <summary>Probe a key regardless of the stored depth (used for move ordering).</summary>
    public bool TryProbe(ulong key, out TTEntry entry)
    {
        int index = (int)(key & _mask);

        // Store writes the payload before the key, so a matching key guarantees
        // that at least one complete payload is present.
        ulong storedKey = Volatile.Read(ref _keys[index]);
        if (storedKey != key)
        {
            entry = default;
            return false;
        }

        ulong packed = Volatile.Read(ref _data[index]) ^ key;
        if (!TryUnpack(packed, out entry))
            return false;

        entry = entry with { Key = key };
        return true;
    }

    /// <summary>Probe a key and require the stored entry to be at least as deep.</summary>
    public bool TryProbe(ulong key, int depth, out TTEntry entry) =>
        TryProbe(key, out entry) && entry.Depth >= depth;

    public void Store(ulong key, int depth, int score, BoundType bound, Move bestMove)
    {
        int index = (int)(key & _mask);

        // Depth-preferred replacement for the same position. Different keys are
        // replaced immediately; the 64-bit key makes collisions rare and the
        // checksum rejects torn payloads.
        if (TryProbe(key, out TTEntry existing) && depth < existing.Depth)
            return;

        ulong packed = Pack(depth, score, bound, bestMove);
        Volatile.Write(ref _data[index], packed ^ key);
        Volatile.Write(ref _keys[index], key);
    }

    private static ulong Pack(int depth, int score, BoundType bound, Move bestMove)
    {
        int clampedDepth = Math.Clamp(depth, 0, (1 << DepthBits) - 1);
        int biasedScore = Math.Clamp(score + ScoreBias, 0, (1 << ScoreBits) - 1);
        int moveRaw = ((int)bestMove.Flag << 12) | (bestMove.From << 6) | bestMove.To;

        ulong payload = (uint)moveRaw
                      | ((ulong)clampedDepth << 16)
                      | ((ulong)biasedScore << 24)
                      | ((ulong)(int)bound << 46);

        return payload | ((ulong)Checksum(payload) << 48);
    }

    private static bool TryUnpack(ulong packed, out TTEntry entry)
    {
        ulong payload = packed & PayloadMask;
        if ((ushort)(packed >> 48) != Checksum(payload))
        {
            entry = default;
            return false;
        }

        int moveRaw = (int)(payload & 0xFFFF);
        int depth = (int)((payload >> 16) & 0xFF);
        int score = (int)((payload >> 24) & ((1 << ScoreBits) - 1)) - ScoreBias;
        var bound = (BoundType)((payload >> 46) & 0x3);
        var move = new Move((moveRaw >> 6) & 0x3F, moveRaw & 0x3F,
                            (MoveFlag)((moveRaw >> 12) & 0xF));

        entry = new TTEntry(0, depth, score, bound, move);
        return true;
    }

    private static ushort Checksum(ulong payload)
    {
        ulong x = payload;
        x ^= x >> 33;
        x *= 0xFF51AFD7ED558CCDUL;
        x ^= x >> 33;
        return (ushort)(x >> 48);
    }
}

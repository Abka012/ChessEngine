using System.Numerics;

public sealed class OpeningBook
{
    private const int EntrySize = 8;

    // Polyglot move encoding:
    //   bits 0-5   = to square
    //   bits 6-11  = from square
    //   bits 12-15 = promotion piece (0=none, 1=knight, 2=bishop, 3=rook, 4=queen)
    private const int MoveToMask = 0x3F;
    private const int MoveFromShift = 6;
    private const int MoveFromMask = 0x3F;
    private const int MovePromoShift = 12;
    private const int MovePromoMask = 0x0F;

    private struct BookEntry
    {
        public ulong Key;
        public ushort Move;
        public ushort Weight;
        public uint Learn;
    }

    private BookEntry[] _entries = Array.Empty<BookEntry>();

    private bool _loaded;

    public bool IsLoaded => _loaded;

    public void Load(string path)
    {
        if (!File.Exists(path))
        {
            _entries = Array.Empty<BookEntry>();
            _loaded = true;
            return;
        }

        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length % EntrySize != 0)
            throw new InvalidDataException($"Polyglot book size {bytes.Length} is not a multiple of {EntrySize}");

        int count = bytes.Length / EntrySize;
        var entries = new BookEntry[count];

        for (int i = 0; i < count; i++)
        {
            int offset = i * EntrySize;
            entries[i] = new BookEntry
            {
                Key = ReadUInt64BigEndian(bytes, offset),
                Move = ReadUInt16BigEndian(bytes, offset + 8),
                Weight = ReadUInt16BigEndian(bytes, offset + 10),
                Learn = ReadUInt32BigEndian(bytes, offset + 12),
            };
        }

        // Polyglot books are sorted by key; sort anyway to be safe.
        Array.Sort(entries, (a, b) => a.Key.CompareTo(b.Key));

        _entries = entries;
        _loaded = true;
    }

    /// <summary>
    /// Probes the book for a move from the given position.
    /// Returns null if no book entry exists, or the position hash if caller wants it.
    /// </summary>
    public (Move move, ulong key)? Probe(Position pos)
    {
        if (!_loaded || _entries.Length == 0)
            return null;

        ulong key = Zobrist.Hash(pos);

        int lo = 0;
        int hi = _entries.Length - 1;
        int found = -1;

        while (lo <= hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (_entries[mid].Key == key)
            {
                found = mid;
                break;
            }
            if (_entries[mid].Key < key)
                lo = mid + 1;
            else
                hi = mid - 1;
        }

        if (found < 0)
            return null;

        // Gather all entries with the same key (multiple book moves for one position).
        var candidates = new List<(ushort move, ushort weight)>();
        int i = found;
        while (i >= 0 && _entries[i].Key == key)
        {
            candidates.Add((_entries[i].Move, _entries[i].Weight));
            i--;
        }
        i = found + 1;
        while (i < _entries.Length && _entries[i].Key == key)
        {
            candidates.Add((_entries[i].Move, _entries[i].Weight));
            i++;
        }

        // Weighted random selection.
        int totalWeight = 0;
        foreach (var c in candidates)
            totalWeight += c.weight;

        if (totalWeight <= 0)
            return null;

        int roll = Random.Shared.Next(totalWeight);
        int running = 0;
        foreach (var c in candidates)
        {
            running += c.weight;
            if (roll < running)
            {
                Move move = DecodeMove(c.move, pos);
                return (move, key);
            }
        }

        return null;
    }

    private static Move DecodeMove(ushort encoded, Position pos)
    {
        int to = encoded & MoveToMask;
        int from = (encoded >> MoveFromShift) & MoveFromMask;
        int promo = (encoded >> MovePromoShift) & MovePromoMask;

        MoveFlag flag = MoveFlag.Quiet;

        // Determine if capture by checking the destination square.
        if (pos.Squares[to] != Piece.None)
            flag = MoveFlag.Capture;

        if (promo != 0)
        {
            bool white = pos.WhiteToMove;
            int colorOffset = white ? 0 : 6;
            Piece promoPiece = (Piece)(colorOffset + promo); // 1=knight, 2=bishop, 3=rook, 4=queen

            flag = flag == MoveFlag.Capture
                ? (MoveFlag)(12 + (promo - 1)) // PromoCaptureKnight..PromoCaptureQueen
                : (MoveFlag)(8 + (promo - 1));  // PromoteKnight..PromoteQueen
        }

        return new Move(from, to, flag);
    }

    private static ulong ReadUInt64BigEndian(byte[] b, int offset)
    {
        return (ulong)b[offset] << 56
             | (ulong)b[offset + 1] << 48
             | (ulong)b[offset + 2] << 40
             | (ulong)b[offset + 3] << 32
             | (ulong)b[offset + 4] << 24
             | (ulong)b[offset + 5] << 16
             | (ulong)b[offset + 6] << 8
             | (ulong)b[offset + 7];
    }

    private static ushort ReadUInt16BigEndian(byte[] b, int offset)
    {
        return (ushort)((b[offset] << 8) | b[offset + 1]);
    }

    private static uint ReadUInt32BigEndian(byte[] b, int offset)
    {
        return (uint)((b[offset] << 24) | (b[offset + 1] << 16) | (b[offset + 2] << 8) | b[offset + 3]);
    }
}

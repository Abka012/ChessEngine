using System.Numerics;

/// <summary>
/// Polyglot-format opening book. Loads a .bin file and probes it using the
/// standard Polyglot Zobrist keys. Moves are decoded and verified against
/// the position's legal move list.
/// </summary>
public sealed class OpeningBook
{
    // Polyglot entry layout: key(u64) + move(u16) + weight(u16) + learn(u32) = 16 bytes.
    private const int EntrySize = 16;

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

    /// <summary>Whether the book has been loaded (or load was attempted with a missing file).</summary>
    public bool IsLoaded => _loaded;

    /// <summary>Number of book entries loaded.</summary>
    public int Count => _entries.Length;

    /// <summary>
    /// Load a Polyglot .bin opening book from the given path.
    /// If the file does not exist, the book is left empty.
    /// </summary>
    /// <param name="path">Path to the .bin book file.</param>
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

        Array.Sort(entries, (a, b) => a.Key.CompareTo(b.Key));

        _entries = entries;
        _loaded = true;
    }

    /// <summary>
    /// Load the opening book from <see cref="CHESS_ENGINE_BOOK"/>, falling back to
    /// <c>./book.bin</c> (walking up parent directories) when present.
    /// Returns the path actually loaded, or null when disabled.
    /// </summary>
    public static string? LoadDefault()
    {
        string? env = Environment.GetEnvironmentVariable("CHESS_ENGINE_BOOK");
        List<string> candidates = new();

        if (!string.IsNullOrWhiteSpace(env))
            candidates.Add(env);

        // Relative book.bin next to the current working directory, then walk up
        // a few parent directories so tests (run from a subdirectory) still find it.
        string current = Directory.GetCurrentDirectory();
        candidates.Add(Path.Combine(current, "book.bin"));
        DirectoryInfo? dir = Directory.GetParent(current);
        for (int i = 0; dir is not null && i < 5; i++)
        {
            candidates.Add(Path.Combine(dir.FullName, "book.bin"));
            dir = Directory.GetParent(dir.FullName);
        }

        foreach (string raw in candidates)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            string path = Path.IsPathRooted(raw) ? raw : Path.Combine(current, raw);
            if (File.Exists(path))
            {
                var book = new OpeningBook();
                book.Load(path);
                return path;
            }
        }

        return null;
    }

    /// <summary>
    /// Probes the book for a move from the given position.
    /// Returns null if no book entry exists, or the decoded legal move.
    /// </summary>
    public (Move move, ulong key)? Probe(Position pos)
    {
        if (!_loaded || _entries.Length == 0)
            return null;

        ulong key = PolyglotHash.Compute(pos);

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

        Span<Move> legal = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, legal);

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
                Move? move = DecodeMove(c.move, pos, legal);
                if (move is not null)
                    return (move.Value, key);
            }
        }

        return null;
    }

    private static Move? DecodeMove(ushort encoded, Position pos, Span<Move> legal)
    {
        int to = encoded & MoveToMask;
        int from = (encoded >> MoveFromShift) & MoveFromMask;
        int promo = (encoded >> MovePromoShift) & MovePromoMask;

        // Castling in Polyglot is encoded as a king two-square quiet move (e.g. e1g1).
        // Match it to the corresponding legal castle move so we emit the right flag.
        foreach (Move m in legal)
        {
            if (m.From != from || m.To != to)
                continue;

            if (promo == 0)
                return m;   // quiet, capture, ep or castle — legal move already has the right flag.

            if (m.IsPromotion && m.PromotionPieceIndex == promo - 1)
                return m;
        }

        return null;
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

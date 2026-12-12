using System.Numerics;

namespace ChessEngine.OpeningBook;

/// <summary>
/// Polyglot-format opening book. Loads a .bin file and probes it using the
/// standard Polyglot Zobrist keys. Moves are decoded and verified against
/// the position's legal move list.
///
/// Selection is coherent: within a game, the book follows a selected opening
/// line as long as valid book moves remain. Weights are treated as selection
/// frequencies, not centipawn evaluations.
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

    // Optional seeded random for reproducible opening selection.
    private Random? _seededRandom;

    /// <summary>Seed used to create <see cref="_seededRandom"/>; null means random.</summary>
    public int? Seed { get; set; }

    /// <summary>Whether the book has been loaded (or load was attempted with a missing file).</summary>
    public bool IsLoaded => _loaded;

    /// <summary>Number of book entries loaded.</summary>
    public int Count => _entries.Length;

    /// <summary>
    /// Creates an empty opening book.
    /// </summary>
    /// <param name="seed">Optional seed for reproducible random selection.</param>
    public OpeningBook(int? seed = null)
    {
        Seed = seed;
        _seededRandom = seed.HasValue ? new Random(seed.Value) : null;
    }

    /// <summary>
    /// Changes the random seed at runtime (for example after a UCI setoption).
    /// Null means non-deterministic selection.
    /// </summary>
    public void SetSeed(int? seed)
    {
        Seed = seed;
        _seededRandom = seed.HasValue ? new Random(seed.Value) : null;
    }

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
                return path;
        }

        return null;
    }

    /// <summary>
    /// Probes the book for a move from the given position.
    /// Returns null if no book entry exists, or the decoded legal move.
    /// </summary>
    /// <param name="pos">Position to probe.</param>
    /// <param name="options">Book selection options.</param>
    /// <param name="openingHistory">Position keys already visited in this game/session (for duplicate avoidance).</param>
    /// <param name="ply">Current ply (0 = first move of the game).</param>
    public (Move move, ulong key)? Probe(
        Position pos,
        BookOptions? options = null,
        IReadOnlyList<ulong>? openingHistory = null,
        int ply = 0)
    {
        options ??= new BookOptions();

        if (!options.Enabled || !_loaded || _entries.Length == 0)
            return null;

        if (ply >= options.MaxPly)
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

        // Gather all legal entries with the same key (multiple book moves for one
        // position). Weights are selection frequencies, not centipawn scores.
        var candidates = new List<(Move move, ushort weight)>();
        int i = found;
        while (i >= 0 && _entries[i].Key == key)
        {
            AddIfLegal(candidates, _entries[i], pos, legal);
            i--;
        }
        i = found + 1;
        while (i < _entries.Length && _entries[i].Key == key)
        {
            AddIfLegal(candidates, _entries[i], pos, legal);
            i++;
        }

        if (candidates.Count == 0)
            return null;

        // Duplicate avoidance: prefer moves that lead to positions not yet visited.
        if (options.AvoidDuplicates && openingHistory is not null)
        {
            var fresh = new List<(Move move, ushort weight)>();
            foreach (var c in candidates)
            {
                Position next = pos.Clone();
                next.MakeMove(c.move);
                ulong nextKey = PolyglotHash.Compute(next);
                bool visited = openingHistory.Contains(nextKey);
                if (!visited)
                    fresh.Add(c);
            }

            // If we have non-duplicate alternatives, use only those. Otherwise,
            // allow duplicates rather than forcing a weak or arbitrary move.
            if (fresh.Count > 0)
                candidates = fresh;
        }

        int totalWeight = 0;
        foreach (var c in candidates)
            totalWeight += c.weight;

        // Select using weighted selection with variety.
        // VarietyLevel 0.0 = always highest weight; 1.0 = fully weighted random.
        Move selected = SelectWeighted(candidates, totalWeight, options, _seededRandom ?? Random.Shared);

        return (selected, key);
    }

    /// <summary>
    /// Select a move from candidates using weighted selection with variety.
    /// VarietyLevel 0.0 always picks the highest-weight move; 1.0 is fully
    /// weighted random; intermediate values bias toward high weights.
    /// </summary>
    private static Move SelectWeighted(
        List<(Move move, ushort weight)> candidates,
        int totalWeight,
        BookOptions options,
        Random bookRng)
    {
        // Sort by weight descending so we can apply variety bias.
        candidates.Sort((a, b) => b.weight.CompareTo(a.weight));

        // Use an explicit per-probe seed when one is provided; otherwise use
        // the book's session random (which may be Random.Shared).
        Random rng = options.Seed.HasValue ? new Random(options.Seed.Value) : bookRng;

        // If weights are not used, or no usable weights exist, select uniformly
        // among the legal candidates rather than returning null.
        bool useWeights = options.WeightedSelection && totalWeight > 0;
        if (!useWeights)
            return candidates[rng!.Next(candidates.Count)].move;

        if (options.VarietyLevel <= 0.0)
        {
            // Deterministic: always highest weight.
            return candidates[0].move;
        }

        if (options.VarietyLevel >= 1.0)
        {
            // Fully weighted random.
            return WeightedRandom(candidates, totalWeight, rng!);
        }

        // Intermediate: raise weights to a power based on variety.
        // VarietyLevel 0.0 => exponent 1.0 (pure weight), 1.0 => exponent 0.0 (uniform)
        double exponent = 1.0 - options.VarietyLevel;
        double total = 0.0;
        var adjusted = new double[candidates.Count];
        for (int i = 0; i < candidates.Count; i++)
        {
            adjusted[i] = Math.Pow(candidates[i].weight, exponent);
            total += adjusted[i];
        }

        double roll = rng!.NextDouble() * total;
        double running = 0.0;
        for (int i = 0; i < candidates.Count; i++)
        {
            running += adjusted[i];
            if (roll < running)
                return candidates[i].move;
        }

        return candidates[^1].move;
    }

    /// <summary>
    /// Pure weighted random selection among candidates.
    /// </summary>
    private static Move WeightedRandom(
        List<(Move move, ushort weight)> candidates,
        int totalWeight,
        Random rng)
    {
        int roll = rng.Next(totalWeight);
        int running = 0;
        foreach (var c in candidates)
        {
            running += c.weight;
            if (roll < running)
                return c.move;
        }

        return candidates[^1].move;
    }

    private static void AddIfLegal(List<(Move move, ushort weight)> candidates,
                                   BookEntry entry, Position pos, Span<Move> legal)
    {
        Move? move = DecodeMove(entry.Move, pos, legal);
        if (move is not null)
            candidates.Add((move.Value, entry.Weight));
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

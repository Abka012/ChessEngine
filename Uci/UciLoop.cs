using ChessEngine.OpeningBook;

/// <summary>
/// Engine-side UCI protocol loop. Reads UCI commands from stdin and writes
/// responses to stdout. Used by GUIs and the match framework (via --uci).
/// </summary>
public static partial class UciLoop
{
    private const string EngineName = "ChessEngine";
    private const string EngineAuthor = "abka";

    private static Position _position = Fen.Parse(Fen.Initial);
    private static int _threads = 1;
    private static int _moveOverheadMs = 10;
    private static bool _sendSearchStatistics;
    private static readonly TimeManagementOptions _timeOptions = new();

    // Polyglot keys of the game so far (including the current position), used
    // for repetition detection during search.
    private static List<ulong> _gameHistory = new() { _position.Hash };

    private static CancellationTokenSource? _cts;
    private static Task? _searchTask;
    private static readonly object _searchLock = new();

    // Opening book for variety (so we don't play the same first moves every game).
    // Loaded from CHESS_ENGINE_BOOK or ./book.bin. Probed on every go call — when
    // the position is not in the book (book line ended), we fall back to search.
    private static OpeningBook? _book;

    // Book configuration options from UCI setoption.
    private static bool _bookEnabled = true;
    private static int _bookMaxPly = 30;
    private static double _bookVariety = 0.3;
    private static int? _bookSeed;

    // Opening history for duplicate avoidance — position keys visited this session.
    private static List<ulong> _openingHistory = new();

    /// <summary>
    /// Main UCI loop: reads commands from stdin until <c>quit</c> or EOF.
    /// Handles <c>uci</c>, <c>isready</c>, <c>ucinewgame</c>, <c>setoption</c>,
    /// <c>position</c>, <c>go</c>, <c>stop</c>, <c>quit</c>.
    /// </summary>
    public static void Run()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.InputEncoding = System.Text.Encoding.UTF8;

        // Load the Polyglot opening book (CHESS_ENGINE_BOOK or ./book.bin) so the
        // engine plays varied openings instead of the same first moves every game.
        string? bookPath = OpeningBook.LoadDefault();
        if (bookPath is not null)
        {
            _book = new OpeningBook(_bookSeed);
            _book.Load(bookPath);
        }

        string? line;
        while ((line = Console.In.ReadLine()) is not null)
        {
            if (line.Length == 0)
                continue;

            try
            {
                if (!HandleCommand(line))
                    break; // quit
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"engine error: {ex}");
            }
        }
    }

    private static bool HandleCommand(string line)
    {
        string cmd = line.Trim();
        var parts = cmd.Split(' ');

        switch (parts[0])
        {
            case "uci":
                Send("id name " + EngineName);
                Send("id author " + EngineAuthor);
                Send("option name Hash type spin default 32 min 1 max 1024");
                Send("option name Threads type spin default 1 min 1 max 128");
                Send("option name Move Overhead type spin default 10 min 0 max 5000");
                Send("option name Time Horizon type spin default 50 min 1 max 1000");
                Send("option name Time Fraction type spin default 5 min 1 max 100");
                Send("option name Hard Time Multiplier type spin default 160 min 100 max 500");
                Send("option name Increment Fraction type spin default 75 min 0 max 100");
                Send("option name Min Think Time type spin default 10 min 0 max 5000");
                Send("option name Opening Book type check default true");
                Send("option name Book Max Ply type spin default 30 min 0 max 100");
                Send("option name Book Variety type spin default 3 min 0 max 10");
                Send("option name Book Seed type spin default 0 min 0 max 1000000");
                Send("option name Search Statistics type check default false");
                Send("uciok");
                return true;

            case "isready":
                WaitForSearch();
                Send("readyok");
                return true;

            case "ucinewgame":
                WaitForSearch();
                Search.Table.Clear();
                _position = Fen.Parse(Fen.Initial);
                _gameHistory = new List<ulong> { _position.Hash };
                _openingHistory = new List<ulong> { _position.Hash };
                return true;

            case "stop":
                CancelSearch();
                return true;

            case "quit":
                CancelSearch();
                WaitForSearch();
                return false;

            case "setoption":
                HandleSetOption(cmd);
                return true;

            case "position":
                HandlePosition(cmd);
                return true;

            case "go":
                HandleGo(cmd);
                return true;

            default:
                // Unknown UCI command — ignore.
                return true;
        }
    }

    private static void HandleSetOption(string cmd)
    {
        // Expected: setoption name <id> [value <value>]
        // Option names may contain spaces (e.g. "Move Overhead"), so parse the
        // text between "name" and "value" rather than a single token.
        const string optionPrefix = "setoption name ";
        if (!cmd.StartsWith(optionPrefix, StringComparison.OrdinalIgnoreCase))
            return;

        string rest = cmd[optionPrefix.Length..];
        int valueIndex = rest.IndexOf(" value ", StringComparison.OrdinalIgnoreCase);
        string name = (valueIndex >= 0 ? rest[..valueIndex] : rest).Trim();
        string? value = valueIndex >= 0 ? rest[(valueIndex + " value ".Length)..].Trim() : null;

        if (name.Length == 0)
            return;

        switch (name)
        {
            case "Hash":
                if (int.TryParse(value, out int mb))
                    Search.SetHashMebibytes(mb);
                break;
            case "Threads":
                if (int.TryParse(value, out int t) && t > 0)
                    _threads = t;
                break;
            case "Move Overhead":
                if (int.TryParse(value, out int o) && o >= 0)
                    _moveOverheadMs = o;
                break;
            case "Time Horizon":
                if (int.TryParse(value, out int horizon) && horizon > 0)
                    _timeOptions.HorizonMoves = horizon;
                break;
            case "Time Fraction":
                if (int.TryParse(value, out int fraction) && fraction is >= 1 and <= 100)
                    _timeOptions.MaxTimeFraction = fraction / 100.0;
                break;
            case "Hard Time Multiplier":
                if (int.TryParse(value, out int hard) && hard is >= 100 and <= 500)
                    _timeOptions.HardMultiplier = hard / 100.0;
                break;
            case "Increment Fraction":
                if (int.TryParse(value, out int incFraction) && incFraction is >= 0 and <= 100)
                    _timeOptions.IncrementFraction = incFraction / 100.0;
                break;
            case "Min Think Time":
                if (int.TryParse(value, out int minThink) && minThink >= 0)
                    _timeOptions.MinThinkMs = minThink;
                break;
            case "Opening Book":
                _bookEnabled = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
                break;
            case "Book Max Ply":
                if (int.TryParse(value, out int mp) && mp >= 0)
                    _bookMaxPly = mp;
                break;
            case "Book Variety":
                if (int.TryParse(value, out int v) && v >= 0 && v <= 10)
                    _bookVariety = v / 10.0;
                break;
            case "Book Seed":
                if (int.TryParse(value, out int s))
                    _bookSeed = s > 0 ? s : null; // 0 means random
                if (_book is not null)
                    _book.SetSeed(_bookSeed);
                break;
            case "Search Statistics":
                _sendSearchStatistics = string.Equals(value, "true",
                    StringComparison.OrdinalIgnoreCase);
                break;
        }
    }

    private static void HandlePosition(string cmd)
    {
        WaitForSearch();

        var parts = cmd.Split(' ');
        int i = 1;
        Position pos = new();

        if (i < parts.Length && parts[i] == "startpos")
        {
            pos = Fen.Parse(Fen.Initial);
            i++;
        }
        else if (i < parts.Length && parts[i] == "fen")
        {
            // fen <four to six FEN fields> [moves ...]
            int take = 0;
            while (take < 6 && i + 1 + take < parts.Length && parts[i + 1 + take] != "moves")
                take++;

            if (take < 4)
                throw new FormatException("position fen needs at least four fields");

            var fenTokens = new string[take];
            Array.Copy(parts, i + 1, fenTokens, 0, take);
            pos = Fen.Parse(string.Join(' ', fenTokens));
            i += take + 1; // +1 for the "fen" token itself
        }
        else
        {
            pos = Fen.Parse(Fen.Initial);
        }

        // Apply moves, remembering every position key for repetition detection.
        var history = new List<ulong> { pos.Hash };
        _openingHistory = new List<ulong> { pos.Hash };
        if (i < parts.Length && parts[i] == "moves")
        {
            i++;
            for (; i < parts.Length; i++)
            {
                if (Move.TryFromUci(parts[i], pos, out Move move))
                {
                    pos.MakeMove(move);
                    history.Add(pos.Hash);
                    _openingHistory.Add(pos.Hash);
                }
                else
                {
                    break; // stop applying on illegal/unknown move
                }
            }
        }

        _position = pos;
        _gameHistory = history;
    }

    private static void HandleGo(string cmd)
    {
        WaitForSearch();

        if (!GoParameters.TryParse(cmd, out var gp))
            return;

        // Keep missing clock fields null: a "go depth N" or "go nodes N"
        // command without clocks must not look like an expired (zero) clock.
        int? myTimeMs = _position.WhiteToMove ? gp.WtimeMs : gp.BtimeMs;
        int? opponentTimeMs = _position.WhiteToMove ? gp.BtimeMs : gp.WtimeMs;
        int? myIncMs = _position.WhiteToMove ? gp.WincMs : gp.BincMs;
        int? opponentIncMs = _position.WhiteToMove ? gp.BincMs : gp.WincMs;

        // Opening book: play a weighted-random book move when the position is in
        // the book. Falls back to search when the book has no entry (book line
        // ended). This applies for the whole game, not just the opening, so we can
        // play full book lines (London, Queen's Gambit, etc.) and different games
        // pick different book moves thanks to weighted random selection.
        if (_book is not null && _bookEnabled)
        {
            var options = new BookOptions
            {
                Enabled = true,
                MaxPly = _bookMaxPly,
                VarietyLevel = _bookVariety,
                WeightedSelection = true,
                AvoidDuplicates = true,
                Seed = _bookSeed,
                HistoryScope = HistoryScope.Session,
            };

            int ply = _gameHistory.Count - 1;
            var probe = _book.Probe(_position, options, _openingHistory, ply);
            if (probe is { } p)
            {
                lock (_searchLock)
                {
                    var bookResult = new SearchResult
                    {
                        BestMove = p.move,
                        Depth = 0,
                        Score = 0,
                        Nodes = 1,
                        Elapsed = TimeSpan.Zero,
                        PrincipalVariation = p.move.ToUci(),
                        RequestedDepth = 0,
                        CompletedDepth = 0,
                        CompletedNormally = true,
                        IsBookMove = true,
                        Status = "Book",
                    };
                    SendInfo(bookResult);
                    SendBestMove(p.move);
                    if (_sendSearchStatistics)
                        SendSearchStatistics(bookResult);
                }
                // Track the position reached by the book move for duplicate
                // avoidance. The next position command will rebuild the full
                // history from the GUI.
                Position afterBookMove = _position.Clone();
                afterBookMove.MakeMove(p.move);
                _openingHistory.Add(afterBookMove.Hash);
                return;
            }
        }

        var limits = TimeManager.FromGo(
            depth: gp.Depth,
            movetimeMs: gp.MovetimeMs,
            myTimeMs: myTimeMs,
            opponentTimeMs: opponentTimeMs,
            myIncMs: myIncMs,
            opponentIncMs: opponentIncMs,
            movestogo: gp.Movestogo,
            overheadMs: _moveOverheadMs,
            options: _timeOptions);

        if (gp.Nodes is long maxNodes)
            limits.MaxNodes = maxNodes;

        // "go infinite" ignores clock and depth limits; it runs until "stop".
        if (gp.Infinite)
        {
            limits.MaxDepth = SearchLimits.MaxDepthDefault;
            limits.SoftLimit = null;
            limits.HardLimit = null;
        }

        limits.Threads = _threads;
        limits.GameHistory = _gameHistory;

        // A pure depth-limited analysis search must not inherit transposition
        // entries from earlier positions: those can change the chosen move at
        // the same requested depth. Clock games keep the table across moves.
        limits.ClearTable = gp.Depth is > 0 && gp.MovetimeMs is null &&
            myTimeMs is null && opponentTimeMs is null &&
            gp.Nodes is null && !gp.Infinite;

        var cts = new CancellationTokenSource();
        limits.Token = cts.Token;

        _cts = cts;
        _searchTask = Task.Run(() =>
        {
            SearchResult result;
            try
            {
                result = Search.Think(_position, limits, r =>
                {
                    lock (_searchLock)
                    {
                        SendInfo(r);
                    }
                });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"search error: {ex}");
                result = new SearchResult { BestMove = FindFallbackMove(_position) };
            }

            try
            {
                lock (_searchLock)
                {
                    SendBestMove(result.BestMove);
                    if (_sendSearchStatistics)
                        SendSearchStatistics(result);
                }
            }
            finally
            {
                lock (_searchLock)
                {
                    if (_cts == cts)
                    {
                        _cts = null;
                        _searchTask = null;
                    }
                }
            }
        });
    }
}

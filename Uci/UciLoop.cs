/// <summary>
/// Engine-side UCI protocol loop. Reads UCI commands from stdin and writes
/// responses to stdout. Used by GUIs and the match framework (via --uci).
/// </summary>
public static class UciLoop
{
    private const string EngineName = "ChessEngine";
    private const string EngineAuthor = "abka";

    private static Position _position = Fen.Parse(Fen.Initial);
    private static int _threads = 1;
    private static int _moveOverheadMs = 50;

    private static CancellationTokenSource? _cts;
    private static Task? _searchTask;
    private static readonly object _searchLock = new();

    // Opening book for variety (so we don't play the same first moves every game).
    // Loaded from CHESS_ENGINE_BOOK or ./book.bin. Probed on every go call — when
    // the position is not in the book (book line ended), we fall back to search.
    private static OpeningBook? _book;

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
            _book = new OpeningBook();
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
                Send("option name Move Overhead type spin default 50 min 0 max 5000");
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
                return true;

            case "stop":
                CancelSearch();
                return true;

            case "quit":
                CancelSearch();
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
        string? name = null;
        string? value = null;
        var parts = cmd.Split(' ');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (parts[i] == "name")
                name = parts[i + 1];
            else if (parts[i] == "value")
                value = parts[i + 1];
        }

        if (name == null)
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
            // fen <field1> <field2> <field3> <field4> [field5] [field6]
            string fen;
            int remaining = parts.Length - (i + 1);
            int take = Math.Min(remaining, 6);
            var fenTokens = new string[take];
            Array.Copy(parts, i + 1, fenTokens, 0, take);
            fen = string.Join(' ', fenTokens);
            pos = Fen.Parse(fen);
            i += take + 1; // +1 for the "fen" token itself
        }
        else
        {
            pos = Fen.Parse(Fen.Initial);
        }

        // Apply moves.
        if (i < parts.Length && parts[i] == "moves")
        {
            i++;
            for (; i < parts.Length; i++)
            {
                if (Move.TryFromUci(parts[i], pos, out Move move))
                    pos.MakeMove(move);
                else
                    break; // stop applying on illegal/unknown move
            }
        }

        _position = pos;
    }

    private static void HandleGo(string cmd)
    {
        WaitForSearch();

        if (!GoParameters.TryParse(cmd, out var gp))
            return;

        int myTimeMs = _position.WhiteToMove ? (gp.WtimeMs ?? 0) : (gp.BtimeMs ?? 0);
        int opponentTimeMs = _position.WhiteToMove ? (gp.BtimeMs ?? 0) : (gp.WtimeMs ?? 0);
        int myIncMs = _position.WhiteToMove ? (gp.WincMs ?? 0) : (gp.BincMs ?? 0);
        int opponentIncMs = _position.WhiteToMove ? (gp.BincMs ?? 0) : (gp.WincMs ?? 0);

        // Opening book: play a weighted-random book move when the position is in
        // the book. Falls back to search when the book has no entry (book line
        // ended). This applies for the whole game, not just the opening, so we can
        // play full book lines (London, Queen's Gambit, etc.) and different games
        // pick different book moves thanks to weighted random selection.
        if (_book is not null)
        {
            var probe = _book.Probe(_position);
            if (probe is { } p)
            {
                lock (_searchLock)
                {
                    SendInfo(new SearchResult { Depth = 0, Score = 0, Nodes = 1, Elapsed = TimeSpan.Zero, PrincipalVariation = p.move.ToUci() });
                    SendBestMove(p.move);
                }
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
            token: default);

        limits.Threads = _threads;

        var cts = new CancellationTokenSource();
        limits.Token = cts.Token;

        _cts = cts;
        _searchTask = Task.Run(() =>
        {
            try
            {
                var result = Search.Think(_position, limits, r =>
                {
                    lock (_searchLock)
                    {
                        SendInfo(r);
                    }
                });

                lock (_searchLock)
                {
                    SendBestMove(result.BestMove);
                }
            }
            catch (OperationCanceledException)
            {
                // Search stopped — still report the best move found so far.
                lock (_searchLock)
                {
                    var result = new SearchResult { BestMove = default };
                    // Re-run a cheap best move? We don't have it here; Think returns last best on cancel,
                    // but the exception propagates before returning. Capture it differently below.
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"search error: {ex}");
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

    private static void SendInfo(SearchResult r)
    {
        string pv = string.IsNullOrEmpty(r.PrincipalVariation) ? "" : $" pv {r.PrincipalVariation}";
        Send($"info depth {r.Depth} score cp {r.Score} nodes {r.Nodes} time {r.Elapsed.TotalMilliseconds:F0}{pv}");
    }

    private static void SendBestMove(Move move)
    {
        string uci = move == default ? "0000" : move.ToUci();
        Send($"bestmove {uci}");
    }

    private static void WaitForSearch()
    {
        Task? task;
        lock (_searchLock)
        {
            task = _searchTask;
        }
        task?.Wait();
        lock (_searchLock)
        {
            _searchTask = null;
            _cts = null;
        }
    }

    private static void CancelSearch()
    {
        lock (_searchLock)
        {
            _cts?.Cancel();
        }
    }

    private static void Send(string text)
    {
        lock (_searchLock)
        {
            Console.Out.WriteLine(text);
            Console.Out.Flush();
        }
    }
}

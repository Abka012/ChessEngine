using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;

/// <summary>
/// Manages a UCI child process (Stockfish or our own engine).
/// Sends UCI commands and parses responses (bestmove, info, readyok, uciok).
/// </summary>
public sealed class UciEngine : IDisposable
{
    private readonly Process _process;
    private readonly StreamWriter _input;
    private readonly StreamReader _output;
    private readonly object _lock = new();

    private Task<string?>? _pendingRead;
    private string _engineName = "unknown";
    private bool _disposed;

    public string EngineName => _engineName;
    public bool IsReady { get; private set; }

    /// <summary>
    /// Whether <see cref="Go"/> should read the post-<c>bestmove</c> statistics
    /// block. Callers can enable this after the UCI handshake based on the
    /// engine name.
    /// </summary>
    public bool ExpectSearchStatistics { get; set; }

    /// <summary>Last line written to the engine's stderr, for diagnostics.</summary>
    public string? LastErrorLine { get; private set; }

    /// <param name="path">Engine executable.</param>
    /// <param name="arguments">Command-line arguments.</param>
    /// <param name="expectSearchStatistics">
    /// Read the human-readable "Search Statistics" block our engine writes after
    /// <c>bestmove</c>. Upstream engines such as Stockfish do not emit it, so
    /// this stays off for them to avoid waiting for data that never arrives.
    /// </param>
    public UciEngine(string path, string? arguments = null, bool expectSearchStatistics = false)
    {
        ExpectSearchStatistics = expectSearchStatistics;

        var psi = new ProcessStartInfo
        {
            FileName = path,
            Arguments = arguments ?? "",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        _process = Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to start engine at {path}");

        _input = _process.StandardInput;
        _output = _process.StandardOutput;

        // Drain stderr so a chatty engine cannot block on a full pipe.
        _ = Task.Run(DrainStandardError);
    }

    private void DrainStandardError()
    {
        try
        {
            while (_process.StandardError.ReadLine() is { } line)
                LastErrorLine = line;
        }
        catch
        {
            // The process was disposed while the drain was active.
        }
    }

    public static UciEngine CreateFromDefaultLocation()
    {
        string? envPath = Environment.GetEnvironmentVariable("CHESS_ENGINE_STOCKFISH");
        if (!string.IsNullOrEmpty(envPath) && File.Exists(envPath))
            return new UciEngine(envPath);

        string defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local", "opt", "stockfish");

        if (Directory.Exists(defaultDir))
        {
            foreach (string name in new[]
            {
                "stockfish-linux-x86-64-universal",
                "stockfish-linux-x86-64-avx2",
                "stockfish",
                "stockfish-ubuntu-x86-64-avx2",
            })
            {
                string candidate = Path.Combine(defaultDir, name);
                if (File.Exists(candidate))
                    return new UciEngine(candidate);
            }
        }

        throw new FileNotFoundException(
            "Stockfish not found. Set CHESS_ENGINE_STOCKFISH to the engine path, " +
            "or place it at ~/.local/opt/stockfish/");
    }

    private void Send(string command)
    {
        lock (_lock)
        {
            _input.WriteLine(command);
            _input.Flush();
        }
    }

    /// <summary>
    /// Read one line with a timeout. The previous implementation used
    /// <see cref="StreamReader.Peek"/>, which blocks when no data is available,
    /// so the timeout could never fire. Keeping a single pending read also makes
    /// process exit and EOF observable.
    /// </summary>
    private string ReadLine(TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero)
            throw new TimeoutException("UCI engine did not respond in time");

        var timer = Stopwatch.StartNew();
        Task<string?> task = _pendingRead ??= _output.ReadLineAsync();

        while (!task.IsCompleted)
        {
            if (timer.Elapsed >= timeout)
                throw new TimeoutException(
                    $"UCI engine did not respond within {timeout.TotalMilliseconds:F0} ms");

            if (_process.HasExited)
            {
                // Give the pending read a moment to observe the closed pipe.
                if (task.Wait(50))
                    break;
                throw new EndOfStreamException("UCI engine process exited unexpectedly");
            }

            Thread.Sleep(2);
        }

        string? line;
        try
        {
            line = task.GetAwaiter().GetResult();
        }
        finally
        {
            _pendingRead = null;
        }

        if (line is null)
            throw new EndOfStreamException("UCI engine closed its output stream");

        return line;
    }

    private string WaitForLine(Predicate<string> match, TimeSpan timeout)
    {
        var timer = Stopwatch.StartNew();
        while (true)
        {
            TimeSpan remaining = timeout - timer.Elapsed;
            if (remaining <= TimeSpan.Zero)
                throw new TimeoutException(
                    $"UCI engine did not respond within {timeout.TotalMilliseconds:F0} ms");

            string line = ReadLine(remaining);

            if (line.StartsWith("id name "))
            {
                _engineName = line[8..].Trim();
            }
            else if (line == "readyok")
            {
                IsReady = true;
            }

            if (match(line))
                return line;
        }
    }

    /// <summary>
    /// Send the <c>uci</c> command and wait for <c>uciok</c>. Populates <see cref="EngineName"/>.
    /// </summary>
    public void Uci()
    {
        IsReady = false;
        Send(UciProtocol.Uci);
        WaitForLine(l => l == "uciok", TimeSpan.FromSeconds(10));

        // Our engine's post-bestmove statistics are opt-in so that GUIs which
        // do not expect extra output stay compatible.
        if (ExpectSearchStatistics)
            Send("setoption name Search Statistics value true");
    }

    /// <summary>
    /// Send <c>isready</c> and wait for <c>readyok</c>.
    /// </summary>
    public void IsReadySync()
    {
        IsReady = false;
        Send(UciProtocol.IsReady);
        WaitForLine(l => l == "readyok", TimeSpan.FromSeconds(10));
        IsReady = true;
    }

    public void UciNewGame()
    {
        Send(UciProtocol.UciNewGame);
    }

    public void Quit()
    {
        if (_disposed)
            return;

        _disposed = true;
        try
        {
            if (!_process.HasExited)
            {
                Send(UciProtocol.Quit);
                if (!_process.WaitForExit(5000))
                {
                    try { _process.Kill(entireProcessTree: true); } catch { }
                    _process.WaitForExit(1000);
                }
            }
        }
        catch
        {
            // The process may already have exited or been killed.
        }

        try { _input.Dispose(); } catch { }
        try { _output.Dispose(); } catch { }
        _process.Dispose();
    }

    /// <summary>
    /// Send a <c>setoption</c> command to the engine.
    /// </summary>
    /// <param name="name">Option name.</param>
    /// <param name="value">Option value.</param>
    public void SetOption(string name, string value)
    {
        Send($"setoption name {name} value {value}");
    }

    /// <summary>
    /// Parsed statistics from a UCI engine's <c>info</c> lines and, when
    /// available, its post-<c>bestmove</c> statistics block.
    /// </summary>
    public sealed class SearchStats
    {
        public int Depth { get; set; }
        public int RequestedDepth { get; set; }
        /// <summary>Deepest fully completed iteration, or -1 when unknown.</summary>
        public int CompletedDepth { get; set; } = -1;

        /// <summary>
        /// Deepest ply reached including quiescence/extensions (UCI
        /// <c>seldepth</c>). Zero when the engine did not report it.
        /// </summary>
        public int SelDepth { get; set; }

        public long Nodes { get; set; }
        public double TimeMs { get; set; }
        public long Nps { get; set; }
        public long TThits { get; set; }
        public int ScoreCp { get; set; }
        public int ScoreMate { get; set; }
        public string? PrincipalVariation { get; set; }
        public string Status { get; set; } = "";

        /// <summary>
        /// Wall-clock time from sending <c>go</c> until <c>bestmove</c> was
        /// received. This is the time that matters to the match clock; parsing
        /// the optional statistics block afterwards must not consume clock time.
        /// </summary>
        public double WallTimeMs { get; set; }

        /// <summary>Whether the post-search statistics block was received.</summary>
        public bool HasStatisticsBlock { get; set; }

        /// <summary>Whether the move came from the opening book (not a search).</summary>
        public bool IsBookMove { get; set; }
    }

    /// <summary>
    /// Send <c>position</c> and <c>go</c> commands, then wait for <c>bestmove</c>.
    /// </summary>
    /// <param name="positionFen">FEN of the position to search from.</param>
    /// <param name="wtime">White's remaining clock (ms), or null.</param>
    /// <param name="btime">Black's remaining clock (ms), or null.</param>
    /// <param name="winc">White's increment (ms), or null.</param>
    /// <param name="binc">Black's increment (ms), or null.</param>
    /// <param name="depth">Fixed depth, or null.</param>
    /// <param name="nodes">Fixed node count, or null.</param>
    /// <param name="movetime">Fixed time per move (ms), or null.</param>
    /// <param name="cancellationToken">Token to cancel the wait.</param>
    /// <param name="stats">Output search statistics parsed from info lines.</param>
    /// <param name="timeoutOverride">Optional response timeout for tests or callers.</param>
    /// <param name="moves">Moves to append to <c>position fen</c>, preserving game history.</param>
    /// <param name="whiteToMove">Side to move when it cannot be inferred from the FEN (for example when moves are appended).</param>
    /// <returns>The bestmove UCI string from the engine.</returns>
    public string Go(string positionFen, int? wtime = null, int? btime = null,
        int? winc = null, int? binc = null, int? depth = null, int? nodes = null,
        int? movetime = null, CancellationToken cancellationToken = default,
        SearchStats? stats = null, TimeSpan? timeoutOverride = null,
        IEnumerable<string>? moves = null, bool? whiteToMove = null,
        TimeManagementOptions? timeOptions = null)
    {
        _ = cancellationToken;

        var responseTimer = Stopwatch.StartNew();
        Send(UciProtocol.Position(positionFen, moves));
        Send(UciProtocol.Go(wtime, btime, winc, binc, depth: depth, nodes: nodes, movetime: movetime));

        TimeSpan timeout = timeoutOverride ?? ComputeTimeout(
            positionFen, wtime, btime, winc, binc, depth, nodes, movetime,
            whiteToMove, timeOptions);

        var collected = new SearchStats();
        bool inStatsBlock = false;

        string line = WaitForLine(l =>
        {
            if (l.StartsWith("bestmove ", StringComparison.Ordinal))
                return true;

            if (l.StartsWith("info ", StringComparison.Ordinal))
            {
                ParseInfoLine(l, collected);
                inStatsBlock = false;
            }
            else if (l.StartsWith("Search Statistics", StringComparison.OrdinalIgnoreCase))
            {
                inStatsBlock = true;
                collected.HasStatisticsBlock = true;
            }
            else if (inStatsBlock)
            {
                if (l.Length == 0)
                    inStatsBlock = false;
                else
                    ParseSearchStatisticsLine(l, collected);
            }

            return false;
        }, timeout);

        collected.WallTimeMs = responseTimer.Elapsed.TotalMilliseconds;

        // Our engine writes a human-readable statistics block after bestmove.
        // Read it now so TT hits, requested/completed depth, and the search
        // status are not lost. Other engines are not queried for this block.
        // A block that already finished before bestmove needs no extra read.
        bool statsBlockOpen = inStatsBlock ||
            (ExpectSearchStatistics && !collected.HasStatisticsBlock);
        if (statsBlockOpen)
        {
            ReadSearchStatisticsBlock(collected, TimeSpan.FromSeconds(2),
                started: inStatsBlock || collected.HasStatisticsBlock);
        }

        if (stats is not null)
            CopyStats(collected, stats, depth);

        return line.Substring("bestmove ".Length).Trim();
    }

    private void ReadSearchStatisticsBlock(SearchStats collected, TimeSpan timeout, bool started)
    {
        var timer = Stopwatch.StartNew();

        while (true)
        {
            TimeSpan remaining = timeout - timer.Elapsed;
            if (remaining <= TimeSpan.Zero)
                return;

            string line;
            try
            {
                line = ReadLine(remaining);
            }
            catch (TimeoutException)
            {
                return;
            }
            catch (EndOfStreamException)
            {
                return;
            }

            if (!started)
            {
                if (line.Length == 0)
                    return;
                if (!line.StartsWith("Search Statistics", StringComparison.OrdinalIgnoreCase))
                    return;
                started = true;
                collected.HasStatisticsBlock = true;
                continue;
            }

            if (line.Length == 0)
                return;

            ParseSearchStatisticsLine(line, collected);
        }
    }

    private static void CopyStats(SearchStats from, SearchStats to, int? requestedDepth)
    {
        to.Depth = from.Depth;
        to.CompletedDepth = from.CompletedDepth >= 0 ? from.CompletedDepth : from.Depth;
        to.SelDepth = from.SelDepth;
        to.RequestedDepth = from.RequestedDepth > 0
            ? from.RequestedDepth
            : (requestedDepth ?? 0);
        to.Nodes = from.Nodes;
        to.TimeMs = from.TimeMs;
        to.Nps = from.Nps;
        to.TThits = from.TThits;
        to.ScoreCp = from.ScoreCp;
        to.ScoreMate = from.ScoreMate;
        to.PrincipalVariation = from.PrincipalVariation;
        to.Status = from.Status;
        to.HasStatisticsBlock = from.HasStatisticsBlock;
        to.WallTimeMs = from.WallTimeMs;

        // Fallback detection for engines (or old builds) that do not send the
        // statistics block: our book moves use depth 0, nodes 1, time 0.
        to.IsBookMove = from.HasStatisticsBlock
            ? from.IsBookMove
            : from.Depth == 0 && from.Nodes == 1 && from.TimeMs == 0;
    }

    /// <summary>
    /// Choose a response timeout from the actual move constraints. The old
    /// fixed 30 s limit cut off legitimate 10+5 and 15+10 searches.
    /// </summary>
    internal static TimeSpan ComputeTimeout(string positionFen,
        int? wtime, int? btime, int? winc, int? binc,
        int? depth, int? nodes, int? movetime, bool? whiteToMove = null,
        TimeManagementOptions? timeOptions = null)
    {
        if (movetime is > 0)
            return TimeSpan.FromMilliseconds(movetime.Value * 2.0 + 5000);

        bool movingSideWhite = whiteToMove ?? true;
        if (!whiteToMove.HasValue)
        {
            string[] fields = positionFen.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length > 1 && fields[1] == "b")
                movingSideWhite = false;
        }

        int? myTime = movingSideWhite ? wtime : btime;
        int? myInc = movingSideWhite ? winc : binc;

        if (myTime is > 0)
        {
            var limits = TimeManager.FromGo(myTimeMs: myTime, myIncMs: myInc,
                overheadMs: 0, options: timeOptions);
            double hardMs = limits.HardLimit?.TotalMilliseconds ?? myTime.Value;

            // This is a hang detector, not a time-management decision. For
            // clocks up to three minutes, allow the full remaining clock; for
            // longer clocks, allow at least three minutes (or 3x our own hard
            // limit, whichever is larger). That way a legal but slow opponent
            // move is not cut off merely because it exceeds our allocation.
            double allowedMs = Math.Max(hardMs * 3.0, Math.Min(myTime.Value, 180_000));
            double budgetMs = Math.Min(myTime.Value, allowedMs);
            return TimeSpan.FromMilliseconds(budgetMs + 5000);
        }

        if (depth is > 0)
            return TimeSpan.FromSeconds(Math.Max(30, Math.Min(depth.Value, 100) * 2.0));
        if (nodes is > 0)
            return TimeSpan.FromSeconds(30);

        return TimeSpan.FromMinutes(5);
    }

    internal static void ParseInfoLine(string line, SearchStats stats)
    {
        var parts = line.Split(' ');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i])
            {
                case "depth":
                    if (int.TryParse(parts[i + 1], out int d))
                    {
                        stats.Depth = d;
                        stats.CompletedDepth = d;
                    }
                    break;
                case "seldepth":
                    if (int.TryParse(parts[i + 1], out int sd))
                        stats.SelDepth = sd;
                    break;
                case "nodes":
                    if (long.TryParse(parts[i + 1], out long n))
                        stats.Nodes = n;
                    break;
                case "nps":
                    if (long.TryParse(parts[i + 1], out long np))
                        stats.Nps = np;
                    break;
                case "tbhits":
                    // Stockfish's tbhits are tablebase hits, not our TT hits.
                    break;
                case "score":
                    if (i + 2 < parts.Length)
                    {
                        if (parts[i + 1] == "cp" && int.TryParse(parts[i + 2], out int cp))
                            stats.ScoreCp = cp;
                        else if (parts[i + 1] == "mate" && int.TryParse(parts[i + 2], out int mate))
                            stats.ScoreMate = mate;
                    }
                    break;
                case "pv":
                    // Collect PV moves until end of line.
                    var pvMoves = new List<string>();
                    for (int j = i + 1; j < parts.Length; j++)
                        pvMoves.Add(parts[j]);
                    stats.PrincipalVariation = string.Join(" ", pvMoves);
                    break;
                case "time":
                    if (double.TryParse(parts[i + 1], NumberStyles.Any, CultureInfo.InvariantCulture, out double t))
                        stats.TimeMs = t;
                    break;
            }
        }
    }

    /// <summary>
    /// Parse one line from the post-search statistics block, for example
    /// <c>Completed Depth: 8</c> or <c>TT Hits: 1234</c>.
    /// </summary>
    internal static void ParseSearchStatisticsLine(string line, SearchStats stats)
    {
        int colon = line.IndexOf(':');
        if (colon < 0)
            return;

        string key = line[..colon].Trim();
        string value = line[(colon + 1)..].Trim();

        switch (key)
        {
            case "Requested Depth":
                if (int.TryParse(value, out int requested))
                    stats.RequestedDepth = requested;
                break;
            case "Completed Depth":
                if (int.TryParse(value, out int completed))
                    stats.CompletedDepth = completed;
                break;
            case "Sel Depth":
                if (int.TryParse(value, out int selDepth))
                    stats.SelDepth = selDepth;
                break;
            case "Nodes":
                if (long.TryParse(value, out long nodes))
                    stats.Nodes = nodes;
                break;
            case "NPS":
                if (long.TryParse(value, out long nps))
                    stats.Nps = nps;
                break;
            case "Time":
                // "12.34 ms"
                int space = value.IndexOf(' ');
                string timeText = space > 0 ? value[..space] : value;
                if (double.TryParse(timeText, NumberStyles.Any, CultureInfo.InvariantCulture, out double time))
                    stats.TimeMs = time;
                break;
            case "TT Hits":
                if (long.TryParse(value, out long ttHits))
                    stats.TThits = ttHits;
                break;
            case "Book Move":
                stats.IsBookMove = value.Equals("Yes", StringComparison.OrdinalIgnoreCase);
                break;
            case "Search Status":
                stats.Status = value;
                break;
        }
    }

    public void Dispose()
    {
        Quit();
        GC.SuppressFinalize(this);
    }
}

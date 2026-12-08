using System.Diagnostics;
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

    private string _engineName = "unknown";

    public string EngineName => _engineName;
    public bool IsReady { get; private set; }

    public UciEngine(string path, string? arguments = null)
    {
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

    private string ReadLine(TimeSpan timeout)
    {
        DateTime deadline = DateTime.Now.Add(timeout);
        while (true)
        {
            TimeSpan remaining = deadline - DateTime.Now;
            if (remaining <= TimeSpan.Zero)
                throw new TimeoutException("Stockfish did not respond in time");

            if (_output.Peek() >= 0 || !_process.HasExited)
            {
                string? line = _output.ReadLine();
                if (line != null)
                    return line;
            }

            Thread.Sleep(5);
        }
    }

    private string WaitForLine(Predicate<string> match, TimeSpan timeout)
    {
        while (true)
        {
            string line = ReadLine(timeout);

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
        try { Send(UciProtocol.Quit); } catch { }
        _process.WaitForExit(5000);
        _input.Dispose();
        _output.Dispose();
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
    /// <returns>The bestmove UCI string from the engine.</returns>
    public string Go(string positionFen, int? wtime = null, int? btime = null,
        int? winc = null, int? binc = null, int? depth = null, int? nodes = null,
        int? movetime = null, CancellationToken cancellationToken = default)
    {
        Send(UciProtocol.Position(positionFen));
        Send(UciProtocol.Go(wtime, btime, winc, binc, depth: depth, nodes: nodes, movetime: movetime));

        TimeSpan timeout = movetime.HasValue
            ? TimeSpan.FromMilliseconds(movetime.Value * 2)
            : TimeSpan.FromSeconds(30);

        string line = WaitForLine(l => l.StartsWith("bestmove "), timeout);
        return line.Substring("bestmove ".Length).Trim();
    }

    public void Dispose()
    {
        Quit();
        GC.SuppressFinalize(this);
    }
}

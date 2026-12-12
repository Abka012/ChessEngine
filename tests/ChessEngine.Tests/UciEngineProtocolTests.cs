using System.Diagnostics;

namespace ChessEngine.Tests;

/// <summary>
/// Protocol-level regression tests using a scripted mock UCI engine. The mock
/// runs as a child process so process exit, delayed output, and timeouts are
/// exercised through the same code path as a real engine.
/// </summary>
public class UciEngineProtocolTests
{
    [Fact]
    public void Go_WaitsForDelayedBestmove_AndParsesIterationAndStatistics()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var mock = new MockUciEngine();
        using UciEngine engine = mock.Start("delayed", expectStatistics: true);
        engine.Uci();
        engine.IsReadySync();

        var stats = new UciEngine.SearchStats();
        var timer = Stopwatch.StartNew();
        string bestmove = engine.Go(Fen.Initial, depth: 2, stats: stats);
        timer.Stop();

        Assert.Equal("e2e4", bestmove);
        Assert.True(timer.Elapsed >= TimeSpan.FromMilliseconds(250),
            $"Go returned after {timer.Elapsed}, before the delayed bestmove");

        Assert.Equal(2, stats.CompletedDepth);
        Assert.Equal(2, stats.RequestedDepth);
        Assert.Equal(300, stats.Nodes);
        Assert.Equal(20.0, stats.TimeMs, 0.01);
        Assert.Equal(15_000, stats.Nps);
        Assert.Equal(7, stats.TThits);
        Assert.Equal("Completed", stats.Status);
        Assert.False(stats.IsBookMove);
        Assert.True(stats.HasStatisticsBlock);
        Assert.True(stats.WallTimeMs >= 250,
            $"Wall time {stats.WallTimeMs}ms should include the delayed bestmove");
    }

    [Fact]
    public void Go_StatisticsBlockDelay_IsNotCountedInBestmoveWallTime()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var mock = new MockUciEngine();
        using UciEngine engine = mock.Start("statsdelay", expectStatistics: true);
        engine.Uci();
        engine.IsReadySync();

        var stats = new UciEngine.SearchStats();
        var timer = Stopwatch.StartNew();
        string bestmove = engine.Go(Fen.Initial, depth: 2, stats: stats);
        timer.Stop();

        Assert.Equal("e2e4", bestmove);
        Assert.True(timer.Elapsed >= TimeSpan.FromMilliseconds(180),
            $"Go should wait for the delayed statistics block, took {timer.Elapsed}");
        Assert.True(stats.WallTimeMs < 150,
            $"Bestmove wall time {stats.WallTimeMs}ms must not include the statistics delay");
        Assert.Equal(2, stats.CompletedDepth);
        Assert.Equal(7, stats.TThits);
    }

    [Fact]
    public void Position_WithHistory_AppendsMoves()
    {
        string position = UciProtocol.Position(Fen.Initial, new[] { "e2e4", "e7e5" });

        Assert.Equal($"position fen {Fen.Initial} moves e2e4 e7e5", position);
    }

    [Fact]
    public void MatchRunner_WaitsForBestmoveAndRecordsIllegalMove()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var mock = new MockUciEngine();
        var config = new MatchConfig
        {
            Mode = MatchMode.MoveTime,
            MoveTimeMs = 50,
            Games = 1,
            Concurrency = 1,
            MoveCap = 1,
            SwapColors = false,
            PrintGames = false,
            EnginePath = mock.ScriptPath,
            EngineArgs = "delayed",
            OpponentPath = mock.ScriptPath,
            OpponentArgs = "delayed",
            Openings = new[] { Fen.Initial },
            UseOpeningBook = false,
        };

        MatchResult result = MatchRunner.Run(config);

        Assert.Equal(1, result.TotalGames);
        Assert.Equal(1, result.EngineAWins);
        Assert.Equal(2, result.MoveStats.Count);

        // Both engines delay bestmove by ~300ms. The match must not return
        // before that, and must never advance without a bestmove.
        Assert.All(result.MoveStats, move =>
            Assert.True(move.ElapsedMs >= 250,
                $"Move elapsed {move.ElapsedMs:F0}ms is shorter than the delayed bestmove"));

        Assert.Equal("e2e4", result.MoveStats[0].MoveUci);
        Assert.Equal("Illegal move", result.MoveStats[1].Status);
    }

    [Theory]
    [InlineData(MatchMode.FixedDepth)]
    [InlineData(MatchMode.Clock)]
    public void MatchRunner_RecordsStatisticsInFixedDepthAndClockModes(MatchMode mode)
    {
        if (OperatingSystem.IsWindows())
            return;

        using var mock = new MockUciEngine();
        var config = new MatchConfig
        {
            Mode = mode,
            Depth = 2,
            ClockBaseMs = 60_000,
            ClockIncrementMs = 0,
            Games = 1,
            Concurrency = 1,
            MoveCap = 1,
            SwapColors = false,
            PrintGames = false,
            EnginePath = mock.ScriptPath,
            EngineArgs = "delayed",
            OpponentPath = mock.ScriptPath,
            OpponentArgs = "delayed",
            Openings = new[] { Fen.Initial },
            UseOpeningBook = false,
        };

        MatchResult result = MatchRunner.Run(config);

        Assert.Equal(1, result.TotalGames);
        Assert.Equal(2, result.MoveStats.Count);
        Assert.All(result.MoveStats, move =>
        {
            Assert.True(move.Nodes > 0, $"Mode {mode}: nodes were not recorded");
            Assert.Equal(2, move.CompletedDepth);
        });

        // The mock always answers e2e4, so after White's legal move Black's
        // reply is illegal. Both attempts must still retain search statistics.
        Assert.Equal("Completed", result.MoveStats[0].Status);
        Assert.Equal("Illegal move", result.MoveStats[1].Status);
        Assert.Equal(1, result.EngineAStats.SearchedMoves);
        Assert.Equal(1, result.EngineBStats.SearchedMoves);
        Assert.True(result.EngineAStats.TotalNodes > 0);
        Assert.True(result.EngineBStats.TotalNodes > 0);
    }

    [Fact]
    public void Go_DepthOnlyWithoutClock_CompletesRequestedDepth()
    {
        if (OperatingSystem.IsWindows())
            return;

        string path = Path.Combine(AppContext.BaseDirectory, "chess-engine");
        Assert.True(File.Exists(path), $"Engine apphost not found at {path}");

        using var engine = new UciEngine(path, "--uci", expectSearchStatistics: true);
        engine.Uci();
        engine.IsReadySync();
        engine.SetOption("Opening Book", "false");
        engine.IsReadySync();

        var stats = new UciEngine.SearchStats();
        string bestmove = engine.Go(Fen.Initial, depth: 4, stats: stats,
            timeoutOverride: TimeSpan.FromSeconds(30));

        Assert.NotEqual("0000", bestmove);
        Assert.True(stats.CompletedDepth >= 4,
            $"A depth-only go without clocks should reach depth 4, got {stats.CompletedDepth}");
        Assert.Equal("Completed", stats.Status);
        Assert.True(stats.HasStatisticsBlock);
    }

    [Fact]
    public void FixedDepth_SearchDoesNotDependOnEarlierSearches()
    {
        if (OperatingSystem.IsWindows())
            return;

        string path = Path.Combine(AppContext.BaseDirectory, "chess-engine");
        Assert.True(File.Exists(path), $"Engine apphost not found at {path}");

        string[] moves =
        {
            "e2e4", "d7d5", "e4d5", "d8d5", "b1c3", "d5a5",
            "d2d4", "g8f6", "c1d2", "a5b6", "g1f3",
        };

        static UciEngine Start(string path)
        {
            var engine = new UciEngine(path, "--uci", expectSearchStatistics: true);
            engine.Uci();
            engine.IsReadySync();
            engine.SetOption("Opening Book", "false");
            engine.IsReadySync();
            return engine;
        }

        string warmMove;
        using (var warm = Start(path))
        {
            // Search the same black-to-move positions as a real game would,
            // warming the transposition table before the critical move.
            for (int ply = 3; ply <= moves.Length; ply += 2)
            {
                warm.Go(Fen.Initial, depth: 5, moves: moves.Take(ply),
                    timeoutOverride: TimeSpan.FromSeconds(30));
            }
            warmMove = warm.Go(Fen.Initial, depth: 5, moves: moves,
                timeoutOverride: TimeSpan.FromSeconds(30));
        }

        string freshMove;
        using (var fresh = Start(path))
        {
            freshMove = fresh.Go(Fen.Initial, depth: 5, moves: moves,
                timeoutOverride: TimeSpan.FromSeconds(30));
        }

        Assert.NotEqual("0000", warmMove);
        Assert.Equal(freshMove, warmMove);
    }

    [Fact]
    public void Go_TerminalResponse_ReturnsImmediatelyWithEmptyMove()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var mock = new MockUciEngine();
        using UciEngine engine = mock.Start("terminal", expectStatistics: true);
        engine.Uci();
        engine.IsReadySync();

        var stats = new UciEngine.SearchStats();
        var timer = Stopwatch.StartNew();
        string bestmove = engine.Go(Fen.Initial, depth: 20, stats: stats);
        timer.Stop();

        Assert.Equal("0000", bestmove);
        Assert.Equal(0, stats.CompletedDepth);
        Assert.Equal("Checkmate", stats.Status);
        Assert.False(stats.IsBookMove);
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Go_MissingBestmove_TimesOut()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var mock = new MockUciEngine();
        using UciEngine engine = mock.Start("missing");
        engine.Uci();
        engine.IsReadySync();

        Assert.Throws<TimeoutException>(() =>
            engine.Go(Fen.Initial, depth: 1, timeoutOverride: TimeSpan.FromMilliseconds(150)));
    }

    [Fact]
    public void Go_UnexpectedProcessExit_ThrowsEndOfStream()
    {
        if (OperatingSystem.IsWindows())
            return;

        using var mock = new MockUciEngine();
        using UciEngine engine = mock.Start("crash");
        engine.Uci();
        engine.IsReadySync();

        Assert.Throws<EndOfStreamException>(() =>
            engine.Go(Fen.Initial, depth: 1, timeoutOverride: TimeSpan.FromSeconds(5)));
    }

    [Theory]
    [InlineData(600_000, 5_000)]   // 10+5
    [InlineData(900_000, 10_000)]  // 15+10
    public void ComputeTimeout_ClockControls_AreNotCappedAtThirtySeconds(
        int baseMs, int incrementMs)
    {
        TimeSpan timeout = UciEngine.ComputeTimeout(Fen.Initial,
            wtime: baseMs, btime: baseMs, winc: incrementMs, binc: incrementMs,
            depth: null, nodes: null, movetime: null);

        Assert.True(timeout > TimeSpan.FromSeconds(30),
            $"Clock timeout {timeout} should exceed the old fixed 30 s cap");
    }

    [Fact]
    public void ComputeTimeout_FiveMinuteClock_HasGenerousHangMargin()
    {
        // Stockfish can spend ~30 s on one 5+0 move even though our own hard
        // limit is much lower; the timeout must not mistake that for a hang.
        TimeSpan timeout = UciEngine.ComputeTimeout(Fen.Initial,
            wtime: 300_000, btime: 300_000, winc: 0, binc: 0,
            depth: null, nodes: null, movetime: null);

        Assert.True(timeout >= TimeSpan.FromMinutes(3),
            $"5+0 timeout {timeout} should be at least three minutes");
    }

    [Fact]
    public void ComputeTimeout_RespectsConfiguredTimeManagementOptions()
    {
        var generous = new TimeManagementOptions
        {
            HorizonMoves = 1,
            MaxTimeFraction = 1.0,
            HardMultiplier = 5.0,
        };

        TimeSpan baseline = UciEngine.ComputeTimeout(Fen.Initial,
            wtime: 600_000, btime: 600_000, winc: 0, binc: 0,
            depth: null, nodes: null, movetime: null);
        TimeSpan configured = UciEngine.ComputeTimeout(Fen.Initial,
            wtime: 600_000, btime: 600_000, winc: 0, binc: 0,
            depth: null, nodes: null, movetime: null,
            timeOptions: generous);

        Assert.True(configured > baseline,
            $"Configured timeout {configured} should exceed default {baseline}");
        Assert.True(configured > TimeSpan.FromMinutes(5),
            $"Configured timeout {configured} should allow the full remaining clock");
    }

    [Fact]
    public void ComputeTimeout_Movetime_GetsOverheadBeyondRequestedTime()
    {
        TimeSpan timeout = UciEngine.ComputeTimeout(Fen.Initial,
            wtime: null, btime: null, winc: null, binc: null,
            depth: null, nodes: null, movetime: 250);

        Assert.True(timeout >= TimeSpan.FromMilliseconds(5_000));
        Assert.True(timeout > TimeSpan.FromMilliseconds(250));
    }

    private sealed class MockUciEngine : IDisposable
    {
        private readonly string _path;

        public MockUciEngine()
        {
            _path = Path.Combine(Path.GetTempPath(),
                $"chessengine-mock-{Guid.NewGuid():N}.sh");
            File.WriteAllText(_path, Script);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(_path,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        public string ScriptPath => _path;

        public UciEngine Start(string scenario, bool expectStatistics = false) =>
            new("/bin/sh", $"\"{_path}\" {scenario}", expectStatistics);

        public void Dispose()
        {
            try { File.Delete(_path); } catch { }
        }

        private const string Script = """
            #!/bin/sh
            scenario="$1"
            while IFS= read -r line; do
              case "$line" in
                uci)
                  printf 'id name MockEngine\n'
                  printf 'uciok\n'
                  ;;
                isready)
                  printf 'readyok\n'
                  ;;
                setoption*|position*|ucinewgame|stop)
                  ;;
                go*)
                  case "$scenario" in
                    delayed)
                      printf 'info depth 1 score cp 10 nodes 100 time 10.00 nps 10000 pv e2e4\n'
                      sleep 0.15
                      printf 'info depth 2 score cp 20 nodes 300 time 20.00 nps 15000 pv e2e4 e7e5\n'
                      sleep 0.15
                      printf 'bestmove e2e4\n'
                      printf 'Search Statistics\n'
                      printf '\055\055\055\055\055\055\055\055\055\055\055\055\055\055\055\055\055\n'
                      printf 'Requested Depth: 2\n'
                      printf 'Completed Depth: 2\n'
                      printf 'Best Move: e2e4\n'
                      printf 'Evaluation: cp 20\n'
                      printf 'Nodes: 300\n'
                      printf 'NPS: 15000\n'
                      printf 'Time: 20.00 ms\n'
                      printf 'TT Hits: 7\n'
                      printf 'Beta Cutoffs: 4\n'
                      printf 'QSearch Nodes: 10\n'
                      printf 'Book Move: No\n'
                      printf 'Search Status: Completed\n'
                      printf '\n'
                      ;;
                    statsdelay)
                      printf 'info depth 1 score cp 10 nodes 100 time 10.00 nps 10000 pv e2e4\n'
                      printf 'info depth 2 score cp 20 nodes 300 time 20.00 nps 15000 pv e2e4 e7e5\n'
                      printf 'bestmove e2e4\n'
                      sleep 0.2
                      printf 'Search Statistics\n'
                      printf 'Requested Depth: 2\n'
                      printf 'Completed Depth: 2\n'
                      printf 'Nodes: 300\n'
                      printf 'NPS: 15000\n'
                      printf 'Time: 20.00 ms\n'
                      printf 'TT Hits: 7\n'
                      printf 'Book Move: No\n'
                      printf 'Search Status: Completed\n'
                      printf '\n'
                      ;;
                    terminal)
                      printf 'info depth 0 score mate 0 nodes 0 time 0.00 nps 0 tbhits 0\n'
                      printf 'bestmove 0000\n'
                      printf 'Search Statistics\n'
                      printf 'Requested Depth: 20\n'
                      printf 'Completed Depth: 0\n'
                      printf 'Nodes: 0\n'
                      printf 'NPS: 0\n'
                      printf 'Time: 0.00 ms\n'
                      printf 'TT Hits: 0\n'
                      printf 'Book Move: No\n'
                      printf 'Search Status: Checkmate\n'
                      printf '\n'
                      ;;
                    missing)
                      sleep 0.5
                      ;;
                    crash)
                      exit 3
                      ;;
                  esac
                  ;;
                quit)
                  exit 0
                  ;;
              esac
            done
            """;
    }
}

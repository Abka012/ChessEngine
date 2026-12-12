# Chess Engine

A C# chess engine with iterative deepening + alpha-beta search, quiescence search,
transposition tables, move ordering, tapered evaluation, a Polyglot `.bin` opening
book, UCI engine mode, and a Stockfish match/testing framework.

Target framework: .NET 11

## Build and run

```bash
# Build everything
dotnet build ChessEngine.slnx -c Release

# Run all tests
dotnet test ChessEngine.slnx

# Run the interactive engine
dotnet run --project chess-engine.csproj -c Release
```

Menu:
```
=== Chess Engine ===
1. Match vs Stockfish (configurable)
2. Play against your engine
3. Run as UCI engine
4. Exit
```

## Non-interactive CLI

The engine also supports non-interactive commands for benchmarking and automated matches:

```bash
# Benchmark on standard positions at a fixed depth
dotnet run --project chess-engine.csproj -c Release -- --bench --depth 8

# Automated match (default opponent: Stockfish)
dotnet run --project chess-engine.csproj -c Release -- --match --games 10 --movetime 100

# Match against another engine build (A/B testing)
dotnet run --project chess-engine.csproj -c Release -- --match --games 60 --movetime 100 \
    --engine ./bin/Release/net11.0/chess-engine \
    --opponent ./bin/Release/net11.0/chess-engine-old

# Match with SPRT early stopping
dotnet run --project chess-engine.csproj -c Release -- --match --games 200 --movetime 100 \
    --sprt 5 --min-games 20 --no-pgn

# Clock match (3+2) with per-move diagnostics
dotnet run --project chess-engine.csproj -c Release -- --match --games 2 \
    --clock-base-ms 180000 --clock-inc-ms 2000 --move-stats

# UCI mode (for GUIs)
dotnet run --project chess-engine.csproj -c Release -- --uci
```

Options: `--bench`, `--depth`, `--match`, `--games`, `--movetime`, `--concurrency`,
`--no-pgn`, `--engine`, `--engine-args`, `--opponent`, `--opponent-args`,
`--opening-file`, `--opening-mode`, `--opening-seed`, `--sprt`, `--min-games`,
`--uci`, `--clock-base-ms`, `--clock-inc-ms`, `--move-overhead`,
`--time-horizon`, `--time-fraction`, `--hard-multiplier`, `--increment-fraction`,
`--min-think-ms`, `--move-stats`, `--move-cap`, `--no-book`, `--book-seed`,
`--book-max-ply`, `--book-variety`.

## Option 1 — Match vs Stockfish

Plays our engine against a locally installed Stockfish using the UCI protocol
(both engines are subprocesses). Choose the time control, number of games, color
swapping, and concurrency. Results include W/L/D, score, and Elo estimate.

Formats:
- **Fixed depth** (5, 10, 15) — `go depth N`
- **Fixed move time** (100ms, 500ms, 1s, 5s) — `go movetime N`
- **Clock-based** (1+0, 3+2, 5+0, 10+5, 15+10) — `go wtime/btime/winc/binc`

```bash
CHESS_ENGINE_STOCKFISH=/path/to/stockfish \
  dotnet run --project chess-engine.csproj -c Release
```

Games are adjudicated for checkmate, stalemate, 50-move rule, threefold
repetition, insufficient material, and move cap. Multiple games can run
concurrently.

## Option 2 — Play against your engine

Pick your color (w/b) and enter UCI moves (e.g. `e2e4`, `e7e5`). The engine
replies with its best move. Type `quit` to abandon.

## Option 3 — Run as UCI engine

Speaks standard UCI on stdin/stdout for use with any UCI GUI:

```bash
dotnet run --project chess-engine.csproj -c Release -- --uci
```

Commands: `uci`, `isready`, `ucinewgame`, `setoption`, `position`
(`startpos`/`fen ... [moves ...]`), `go` (`depth`, `movetime`, `wtime`/`btime`,
`winc`/`binc`, `movestogo`), `stop`, `quit`.

Replies with `info` lines during search and `bestmove <uci>` when done.

## UCI Options

In addition to standard UCI options (`Hash`, `Threads`, `Move Overhead`), the
engine supports opening book configuration:

| Option | Type | Default | Description |
|---|---|---|---|
| `Opening Book` | check | true | Enable/disable Polyglot opening book |
| `Book Max Ply` | spin | 30 | Maximum ply at which book is consulted |
| `Book Variety` | spin | 3 | Selection variety (0-10, 0=highest weight only, 10=fully weighted random) |
| `Book Seed` | spin | 0 | Random seed for reproducible opening selection (0=random) |

Example UCI session:
```
setoption name Opening Book value true
setoption name Book Max Ply value 20
setoption name Book Variety value 5
setoption name Book Seed value 42
```

## Opening schedules

`--opening-mode variety` (default) assigns a different opening to consecutive
games when possible. `--opening-mode paired` assigns the same opening to pairs
of games with colors swapped for fairer strength comparisons. `--opening-seed`
makes the schedule reproducible; without it, each match uses a fresh random
schedule. Duplicate opening positions are removed from the default pool.

## Search Statistics

The post-`bestmove` `Search Statistics` block is opt-in for GUI compatibility:

```
setoption name Search Statistics value true
```

The match runner enables it automatically. The block contains:
- Requested/Completed depth, best move, evaluation, nodes, NPS, time
- TT hits, beta cutoffs, quiescence nodes, book move flag, search status

Example:
```
Search Statistics
-----------------
Requested Depth: 3
Completed Depth: 3
Best Move: e2e4
Evaluation: cp 25
Nodes: 1523
NPS: 47786
Time: 32 ms
TT Hits: 32
Beta Cutoffs: 61
QSearch Nodes: 791
Book Move: No
Search Status: Completed
```

## PGN Output

Match games include full PGN output with proper SAN notation. Built-in opening
positions carry verified move histories, so their games begin at move 1 without
`[SetUp "1"]`/`[FEN "..."]` headers. Those headers are used only for genuine
custom starting positions that have no verified history, and moves are never
fabricated.


## Environment variables

Create a `.env` file in the project root (gitignored):

```env
CHESS_ENGINE_STOCKFISH=/path/to/stockfish
CHESS_ENGINE_BOOK=/path/to/book.bin
CHESS_ENGINE_TBS=/path/to/tablebases
LICHESS_TOKEN=your_lichess_bot_token
```

| Variable | Purpose | Default |
|---|---|---|
| `CHESS_ENGINE_STOCKFISH` | Path to Stockfish binary | `~/.local/opt/stockfish/` (auto-discover) |
| `CHESS_ENGINE_BOOK` | Path to Polyglot `.bin` opening book | `./book.bin` if present |
| `CHESS_ENGINE_TBS` | Path to Syzygy tablebase directory | `tablebases/` |
| `LICHESS_TOKEN` | Lichess bot API token | None |

Load with: `set -a; source .env; set +a` then run.

## Testing

```bash
dotnet test ChessEngine.slnx
```

## License

MIT License

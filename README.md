# Chess Engine

A C# chess engine with iterative deepening + alpha-beta search, quiescence search,
transposition tables, move ordering, tapered evaluation, a Polyglot `.bin` opening
book, endgame tablebases, a UCI engine mode, and a Stockfish match/testing framework.

Target framework: .NET 11

## Project structure

```
chess-engine.csproj          # Main engine executable
Program.cs                   # Thin console dispatcher (menu + --uci)
Search/                      # Iterative deepening, time management, TT, move ordering
Evaluation/                  # Tapered evaluation (partial class per term)
OpeningBook/                 # Polyglot .bin opening book (standard Polyglot Zobrist keys)
Tablebases/                  # Syzygy tablebase probing (skeleton)
Uci/                         # UCI engine loop + UCI client + Stockfish match runner
Lichess/                     # Lichess API client + bot loop (skeleton)
Cli/                         # Console commands (menu options)
MoveGeneration/              # Move generation, Position, MakeMove/UnmakeMove
Bitboards/                   # Bitboard helpers, magic bitboards, attacks
Perft/                       # Perft node counting
tests/ChessEngine.Tests/     # xUnit test project
```

## Build and run

```bash
# Build everything
dotnet build ChessEngine.slnx -c Release

# Run all tests
dotnet test ChessEngine.slnx

# Run the interactive engine
dotnet run --project chess-engine.csproj -c Release
```

When you run the engine, you get a menu:

```
=== Chess Engine ===
1. Match vs Stockfish (configurable)
2. Play against your engine
3. Run as UCI engine
4. Exit
```

### Option 1 — Match vs Stockfish (configurable)

Plays your engine against a locally installed Stockfish using the UCI protocol
(both engines are launched as subprocesses). You pick the time control, number of
games, color swapping, and concurrency. Results include wins/losses/draws and an
Elo estimate with a 95% confidence interval.

Supported formats:
- **Fixed depth** (e.g. 5, 10, 15) — `go depth N`
- **Fixed move time** (e.g. 100ms, 500ms, 1s, 5s) — `go movetime N`
- **Clock-based** (e.g. 1+0, 3+2, 5+0, 10+5) — `go wtime/btime/winc/binc`

```bash
export CHESS_ENGINE_STOCKFISH=/path/to/stockfish
dotnet run --project chess-engine.csproj -c Release
# Choose option 1, then follow the prompts.
```

Games are adjudicated for checkmate, stalemate, the 50-move rule, threefold
repetition, insufficient material, and a move cap. Several games can run
concurrently, and each engine search uses multiple threads (root splitting).

### Option 2 — Play against your engine

You pick your color (white or black) and enter moves in UCI format
(e.g. `e2e4`, `e7e5`). The engine replies with its best move.

```bash
dotnet run --project chess-engine.csproj -c Release
# Choose option 2
# Pick color: w or b
# Enter moves: e2e4, g1f3, etc.
```

Type `quit` to abandon a game.

### Option 3 — Run as UCI engine

The engine speaks the standard UCI protocol on stdin/stdout, so it can be used
by any UCI-compatible GUI or by the match framework:

```bash
dotnet run --project chess-engine.csproj -c Release -- --uci
```

Supported commands: `uci`, `isready`, `ucinewgame`, `setoption`, `position`
(`startpos`/`fen ... [moves ...]`), `go` (`depth`, `movetime`, `wtime`/`btime`,
`winc`/`binc`, `movestogo`), `stop`, `quit`.

The engine replies with `info` lines during the search and finishes with
`bestmove <uci>`.

## Search

The engine uses iterative deepening from depth 1 up to a configurable maximum
(default 64). Each completed iteration keeps its best move, so if the search is
stopped (time limit, `stop`, or cancellation) it returns the best move from the
last fully finished iteration rather than a partial one.

Time control:
- `go movetime N` — fixed time per move.
- `go wtime N btime N winc N binc N` — clock-based thinking time, allocated from
  the remaining clock plus a fraction of the increment, with a safety margin so
  the engine never flags on time.
- `go depth N` — fixed maximum depth.

Other search features:
- Transposition table (exact / lower-bound / upper-bound entries).
- Move ordering: transposition-table move, MVV-LVA captures, promotions, killers,
  history.
- Principal variation search (PVS) with null-window searches.
- Mate/stalemate-aware scoring (`±MATE - ply`), check evasions in quiescence.
- Root splitting across threads (`setoption name Threads N`).

## Opening book

The engine probes a Polyglot `.bin` opening book using the standard Polyglot
Zobrist keys (781-entry Random64 table). Download a book from
https://github.com/ChrisWhittington/polyglot-books and place it in the project
root renamed to `book.bin`:

```bash
cp ~/Downloads/<book>.bin ./book.bin
```

The book path is read from `CHESS_ENGINE_BOOK`, falling back to `./book.bin` in
the working directory. If the file is missing or no book move is found, the
engine falls back to search.

## Environment variables

Create a `.env` file in the project root (it is already gitignored):

```env
CHESS_ENGINE_STOCKFISH=/path/to/stockfish
CHESS_ENGINE_BOOK=/path/to/book
CHESS_ENGINE_TBS=/path/to/tablebases
LICHESS_TOKEN=your_lichess_bot_token_here
```

Load it before running:

```bash
# Bash / Zsh
set -a; source .env; set +a
dotnet run --project chess-engine.csproj -c Release

# Or inline
CHESS_ENGINE_STOCKFISH=/path/to/stockfish dotnet run --project chess-engine.csproj -c Release
```

| Variable | Purpose | Default |
|---|---|---|
| `CHESS_ENGINE_STOCKFISH` | Path to Stockfish binary | `~/.local/opt/stockfish/` (auto-discover) |
| `CHESS_ENGINE_BOOK` | Path to Polyglot `.bin` opening book | `./book.bin` if present |
| `CHESS_ENGINE_TBS` | Path to Syzygy tablebase directory | `tablebases/` |
| `LICHESS_TOKEN` | Lichess bot API token | None (Lichess disabled) |

## Stockfish installation (for live play and matches)

1. Download Stockfish for your platform from https://stockfishchess.org/download/
2. Place the binary somewhere on disk (e.g. `~/.local/opt/stockfish/`)
3. Make it executable:
   ```bash
   chmod +x ~/.local/opt/stockfish/stockfish-linux-x86-64-universal
   ```
4. Set `CHESS_ENGINE_STOCKFISH` in your `.env` or export it:
   ```bash
   export CHESS_ENGINE_STOCKFISH=/path/to/stockfish
   ```

The engine auto-discovers Stockfish from `~/.local/opt/stockfish/` using common
names (`stockfish-linux-x86-64-universal`, `stockfish-linux-x86-64-avx2`,
`stockfish`), or you can override with `CHESS_ENGINE_STOCKFISH`.

## Endgame tablebases (Syzygy)

The engine includes a Syzygy tablebase probing skeleton.

1. Download Syzygy tablebases (WDL + DTZ) from https://syzygy-tables.info/
2. Place `.rtbw` and `.rtbz` files in a directory.
3. Set `CHESS_ENGINE_TBS` in your `.env`:
   ```env
   CHESS_ENGINE_TBS=/path/to/tablebases
   ```
4. Tablebase probing is active for positions with ≤ 6 pieces.

File discovery uses Syzygy naming (e.g. `KQvK.rtbw`, `KQvK.rtbz`).
Full index calculation and probing is a stub — implement the indexer in
`Tablebases/Tablebases.cs`.

## UCI client + Stockfish match runner

The `Uci/` folder contains:
- `UciEngine.cs` — manages a UCI child process (Stockfish or our own engine),
  sends UCI commands, parses `bestmove`, `info`, `readyok`, `uciok`.
- `UciProtocol.cs` — UCI message construction and `info` line parsing.
- `UciLoop.cs` — engine-side UCI protocol (responds to `go`, `position`, etc.).
- `GoParameters.cs` — parsing of `go` command arguments.
- `MatchRunner.cs` — plays our engine vs Stockfish using the UCI protocol,
  with configurable time controls, adjudication, and Elo estimation.

## Lichess bot (skeleton, no credentials committed)

The `Lichess/` folder contains:
- `LichessClient.cs` — HTTP client for Lichess API (account, challenge stream,
  accept challenge, game stream, submit move).
- `BotLoop.cs` — main bot loop: accepts challenges, plays games using the engine.
- `Models.cs` — minimal DTOs for challenge/game events.

Setup:
1. Create a bot account on Lichess.
2. Generate an API token from your bot account settings.
3. Set `LICHESS_TOKEN` in your `.env`:
   ```env
   LICHESS_TOKEN=your_token_here
   ```
4. Run the bot:
   ```csharp
   var token = Environment.GetEnvironmentVariable("LICHESS_TOKEN");
   var bot = new BotLoop(token, searchDepth: 3);
   await bot.RunAsync();
   ```

The bot accepts standard time controls between 60s and 3600s, declines
non-standard variants, and plays using opening book → search → tablebases.

## Testing

The xUnit test project (`tests/ChessEngine.Tests/`) covers:

- `OpeningBookTests.cs` — Polyglot hash (matches the standard initial-position
  key `0x463B96181691FC9C`), book loading, and book probing at the initial position
- `EvaluatorTests.cs` — evaluation values, side-to-move perspective, phase computation, tapering
- `EvaluationTermTests.cs` — individual terms (bishop pair, mobility, pawn structure, rook placement, king safety)
- `SearchTests.cs` — quiescence scores, search depths, position immutability
- `PositionTests.cs` — make/unmake restoration, FEN round-trip
- `PerftTests.cs` — known perft node counts (initial position 20/400/8902, Kiwipete 48/2039)
- `StockfishTests.cs` — live UCI test against Stockfish (skipped if Stockfish not installed)

Run with:

```bash
dotnet test ChessEngine.slnx
```

## License

MIT License

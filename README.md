# Chess Engine

A C# chess engine with negamax + alpha-beta search, quiescence search,
tapered evaluation, opening book, endgame tablebases, UCI client, and
a Lichess bot skeleton.

Target framework: .NET 11

## Project structure

```
chess-engine.csproj          # Main engine executable
Search/AlphaBetaSearch.cs    # Negamax + alpha-beta + quiescence
Evaluation/                  # Tapered evaluation (partial class per term)
OpeningBook/                 # Polyglot .bin opening book + Zobrist hashing
Tablebases/                  # Syzygy tablebase probing (skeleton)
Uci/                         # UCI client + Stockfish match runner
Lichess/                     # Lichess API client + bot loop (skeleton)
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
1. Watch engine vs Stockfish (live)
2. Play against your engine
3. Exit
```

### Option 1 — Watch engine vs Stockfish (live)

The engine plays against Stockfish, alternating colors each game.
The board is printed after every move, and the game result is tallied.

```bash
export CHESS_ENGINE_STOCKFISH=/path/to/stockfish
dotnet run --project chess-engine.csproj -c Release
# Choose option 1
```

Replace `/path/to/stockfish` with your Stockfish binary path, e.g.:
`stockfish-linux-x86-64-universal`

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

### `CHESS_ENGINE_BOOK` — opening book path

Download a Polyglot `.bin` opening book from
https://github.com/ChrisWhittington/polyglot-books and place the `.bin`
file in the **root of this directory** (renamed to `book.bin`):

```bash
cp ~/Downloads/<book>.bin ./book.bin
```

Then set the path in `.env` (relative path works when running from the project root):

```env
CHESS_ENGINE_BOOK=./book.bin
```

Or use an absolute path:

```env
CHESS_ENGINE_BOOK=/path/to/book.bin
```

The engine probes the book at the root position before searching. If the
file does not exist or no book move is found, it falls back to negamax
search.

## Stockfish installation (for live play)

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

The engine auto-discovers Stockfish from `~/.local/opt/stockfish/` using
common names (`stockfish-linux-x86-64-universal`, `stockfish-linux-x86-64-avx2`, `stockfish`),
or you can override with `CHESS_ENGINE_STOCKFISH`.

## Endgame tablebases (Syzygy)

The engine includes a Syzygy tablebase probing skeleton.

1. Download Syzygy tablebases (WDL + DTZ) from
   https://syzygy-tables.info/
2. Place `.rtbw` and `.rtbz` files in a directory.
3. Set `CHESS_ENGINE_TBS` in your `.env`:
   ```env
   CHESS_ENGINE_TBS=/path/to/tablebases
   ```
4. Tablebase probing is active for positions with ≤ 6 pieces.

File discovery uses Syzygy naming (e.g. `KQvK.rtbw`, `KQvK.rtbz`).
Full index calculation and probing is a stub — point it at your tablebase
directory and implement the indexer in `Tablebases/Tablebases.cs`.

## UCI client + Stockfish match runner

The `Uci/` folder contains:
- `UciEngine.cs` — manages a Stockfish child process, sends UCI commands,
  parses `bestmove`, `info`, `readyok`, `uciok`.
- `UciProtocol.cs` — UCI message construction and `info` line parsing.
- `MatchRunner.cs` — plays your engine vs Stockfish, alternating colors,
  adjudicating checkmate/stalemate.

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

## Configuration environment variables

| Variable | Purpose | Default |
|---|---|---|
| `CHESS_ENGINE_STOCKFISH` | Path to Stockfish binary | `~/.local/opt/stockfish/` (auto-discover) |
| `CHESS_ENGINE_BOOK` | Path to Polyglot `.bin` opening book (from https://github.com/ChrisWhittington/polyglot-books) | None (book disabled) |
| `CHESS_ENGINE_TBS` | Path to Syzygy tablebase directory | `tablebases/` |
| `LICHESS_TOKEN` | Lichess bot API token | None (Lichess disabled) |

## License

MIT License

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

## Option 1 — Match vs Stockfish

Plays our engine against a locally installed Stockfish using the UCI protocol
(both engines are subprocesses). Choose the time control, number of games, color
swapping, and concurrency. Results include W/L/D, score, and Elo estimate.

Formats:
- **Fixed depth** (5, 10, 15) — `go depth N`
- **Fixed move time** (100ms, 500ms, 1s, 5s) — `go movetime N`
- **Clock-based** (1+0, 3+2, 5+0, 10+5) — `go wtime/btime/winc/binc`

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

## Opening book

The engine probes a Polyglot `.bin` opening book (standard Polyglot Zobrist keys,
781-entry Random64 table). Download a book from
https://github.com/ChrisWhittington/polyglot-books and place it as `book.bin`:

```bash
cp ~/Downloads/<book>.bin ./book.bin
```

The book path is read from `CHESS_ENGINE_BOOK`, falling back to `./book.bin`.
If missing or no book move is found, the engine falls back to search. Book moves
are chosen with weighted random selection, so different games can play different
openings (London, Queen's Gambit, etc.).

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

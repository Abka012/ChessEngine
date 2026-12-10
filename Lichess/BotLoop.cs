using OpeningBookClass = ChessEngine.OpeningBook.OpeningBook;
using System.Numerics;

namespace ChessEngine.Lichess;

public sealed class BotLoop
{
    private readonly LichessClient _client;
    private readonly int _searchDepth;
    private readonly OpeningBookClass? _book;
    private readonly bool _useTablebases;

    public BotLoop(string apiToken, int searchDepth = 3,
        OpeningBookClass? book = null, bool useTablebases = false)
    {
        _client = new LichessClient(apiToken);
        _searchDepth = searchDepth;
        _book = book;
        _useTablebases = useTablebases;
    }

    public async Task RunAsync(CancellationToken ct = default)
    {
        Account account = await _client.GetAccountAsync(ct);
        Console.WriteLine($"Logged in as {account.Username} (id={account.Id})");

        await foreach (Challenge challenge in _client.StreamChallengesAsync(ct))
        {
            if (ct.IsCancellationRequested)
                break;

            Console.WriteLine($"Challenge from {challenge.Challenger.Name}: {challenge.TimeControl.Type} {challenge.TimeControl.Seconds}+{challenge.TimeControl.Increment}");

            if (!ShouldAccept(challenge))
            {
                Console.WriteLine("  Declining challenge.");
                continue;
            }

            Console.WriteLine("  Accepting challenge.");
            await _client.AcceptChallengeAsync(challenge.Id, ct);

            // After accepting, Lichess creates a game. We need the game ID.
            // In a real bot, you'd get the gameId from the challenge event stream.
            // For this skeleton, we accept and wait; game handling is shown below.
        }
    }

    private static bool ShouldAccept(Challenge challenge)
    {
        // Accept only standard variant, non-rated or rated, reasonable time controls.
        if (!challenge.Variant.Standard)
            return false;

        // Accept blitz/rapid/classical, skip bullet and correspondence
        int seconds = challenge.TimeControl.Seconds;
        int increment = challenge.TimeControl.Increment;

        if (seconds < 60 || seconds > 3600)
            return false;

        return true;
    }

    public async Task PlayGameAsync(string gameId, string myColor, CancellationToken ct = default)
    {
        bool amWhite = string.Equals(myColor, "white", StringComparison.OrdinalIgnoreCase);

        await foreach (GameEvent evt in _client.StreamGameAsync(gameId, ct))
        {
            if (ct.IsCancellationRequested)
                break;

            if (evt.Type == "gameFull")
            {
                // Initial game state — if it's our turn, move
                if ((amWhite && evt.Status != "") || (!amWhite && evt.Status != ""))
                {
                    // We'd parse the initial FEN from evt.State or the gameFull payload
                    // For now, the skeleton shows the structure.
                }
            }
            else if (evt.Type == "gameState")
            {
                // Moves have been made. If it's our turn, compute and play.
                if (IsMyTurn(evt, amWhite))
                {
                    string fen = StateToFen(evt.State);
                    Move bestMove = SelectMove(fen);
                    string uci = bestMove.ToUci();

                    Console.WriteLine($"Playing {uci} in game {gameId}");
                    await _client.MakeMoveAsync(gameId, uci, ct);
                }
            }
            else if (evt.Type == "chatLine" || evt.Type == "rematch")
            {
                // Ignore
            }
        }
    }

    private static bool IsMyTurn(GameEvent evt, bool amWhite)
    {
        // Simplified: check if the last move was by opponent
        // In a real implementation, parse evt.State to determine side to move
        return false;
    }

    private static string StateToFen(string state)
    {
        // Parse Lichess gameState (which contains FEN or moves) into a FEN string
        // For skeleton purposes, return initial FEN
        return Fen.Initial;
    }

    private Move SelectMove(string fen)
    {
        Position pos = Fen.Parse(fen);

        // Tablebase probe for endgames
        if (_useTablebases)
        {
            if (Tablebases.Probe(pos, out int wdl, out int dtz))
            {
                // Use tablebase info to guide move selection
                // Simplified: just fall through to search
            }
        }

        // Opening book
        if (_book != null)
        {
            var probe = _book.Probe(pos);
            if (probe.HasValue)
                return probe.Value.move;
        }

        // Search
        return Search.BestMove(pos, _searchDepth, _book);
    }
}

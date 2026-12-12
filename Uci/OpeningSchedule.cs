using System.Security.Cryptography;

/// <summary>
/// How match openings are assigned across games.
/// </summary>
public enum OpeningScheduleMode
{
    /// <summary>Use a different opening for each game when possible.</summary>
    Variety,

    /// <summary>Use the same opening for a pair of games with colors swapped.</summary>
    Paired,
}

/// <summary>A game's planned starting position and optional PGN move history.</summary>
internal sealed record PlannedGame(
    int Index,
    bool EngineAWhite,
    string StartFen,
    string[]? OpeningMoves);

/// <summary>
/// Builds a reproducible, shuffled opening schedule. Default opening FENs are
/// deduplicated so repeated entries cannot bias selection.
/// </summary>
internal static class OpeningSchedule
{
    public static List<PlannedGame> Build(MatchConfig config)
    {
        List<OpeningDefinition> pool = BuildPool(config);
        if (pool.Count == 0)
            pool.Add(new OpeningDefinition(Fen.Initial, null));

        Random rng = config.OpeningSeed.HasValue
            ? new Random(config.OpeningSeed.Value)
            : new Random(RandomNumberGenerator.GetInt32(int.MaxValue));

        Shuffle(pool, rng);

        var games = new List<PlannedGame>(Math.Max(0, config.Games));
        if (config.Games <= 0)
            return games;

        int poolIndex = 0;
        OpeningDefinition? previous = null;

        if (config.OpeningMode == OpeningScheduleMode.Paired)
        {
            int pairCount = (config.Games + 1) / 2;
            for (int pair = 0; pair < pairCount; pair++)
            {
                OpeningDefinition opening = NextOpening(pool, ref poolIndex, rng, previous);
                previous = opening;

                int firstGame = pair * 2;
                games.Add(CreateGame(firstGame, config, opening));
                if (firstGame + 1 < config.Games)
                    games.Add(CreateGame(firstGame + 1, config, opening));
            }
        }
        else
        {
            for (int i = 0; i < config.Games; i++)
            {
                OpeningDefinition opening = NextOpening(pool, ref poolIndex, rng, previous);
                previous = opening;
                games.Add(CreateGame(i, config, opening));
            }
        }

        return games;
    }

    private static List<OpeningDefinition> BuildPool(MatchConfig config)
    {
        var pool = new List<OpeningDefinition>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (config.Openings is { Count: > 0 })
        {
            foreach (string fen in config.Openings)
            {
                string trimmed = fen.Trim();
                if (trimmed.Length > 0 && seen.Add(trimmed))
                    pool.Add(new OpeningDefinition(trimmed, null));
            }
            return pool;
        }

        for (int i = 0; i < MatchRunner.DefaultOpenings.Length; i++)
        {
            string fen = MatchRunner.DefaultOpenings[i];
            if (!seen.Add(fen))
                continue;

            string[]? moves = i < MatchRunner.DefaultOpeningMoves.Length
                ? MatchRunner.DefaultOpeningMoves[i]?.ToArray()
                : null;
            pool.Add(new OpeningDefinition(fen, moves));
        }

        return pool;
    }

    private static PlannedGame CreateGame(int index, MatchConfig config,
        OpeningDefinition opening) => new(
            index,
            config.SwapColors ? index % 2 == 0 : true,
            opening.Fen,
            opening.Moves);

    private static OpeningDefinition NextOpening(List<OpeningDefinition> pool,
        ref int poolIndex, Random rng, OpeningDefinition? previous)
    {
        if (poolIndex >= pool.Count)
        {
            Shuffle(pool, rng);
            poolIndex = 0;

            // Do not immediately repeat the opening from the previous cycle.
            if (previous is not null && pool.Count > 1 && pool[0].Fen == previous.Fen)
                (pool[0], pool[1]) = (pool[1], pool[0]);
        }

        return pool[poolIndex++];
    }

    private static void Shuffle<T>(IList<T> items, Random rng)
    {
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private sealed record OpeningDefinition(string Fen, string[]? Moves);
}

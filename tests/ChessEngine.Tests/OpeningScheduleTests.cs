namespace ChessEngine.Tests;

/// <summary>
/// Tests for the opening schedule builder used by <see cref="MatchRunner"/>.
/// </summary>
public class OpeningScheduleTests
{
    private static MatchConfig Config(params string[] openings) => new()
    {
        Games = 6,
        SwapColors = true,
        OpeningMode = OpeningScheduleMode.Variety,
        Openings = openings,
    };

    private static MatchConfig Config(OpeningScheduleMode mode, params string[] openings) => new()
    {
        Games = 6,
        SwapColors = true,
        OpeningMode = mode,
        Openings = openings,
    };

    private static string E4() => "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKB1R w KQkq - 0 1";
    private static string E5() => "rnbqkbnr/pppp1ppp/8/4p3/4P3/8/PPPP1PPP/RNBQKB1R w KQkq - 0 2";
    private static string D4() => "rnbqkbnr/pppppppp/8/8/3P4/8/PPP1PPPP/RNBQKB1R w KQkq - 0 1";

    [Fact]
    public void Variety_ConsecutiveGamesUseDifferentOpenings()
    {
        var config = Config(OpeningScheduleMode.Variety, E4(), E5(), D4());
        var schedule = OpeningSchedule.Build(config);

        Assert.Equal(config.Games, schedule.Count);
        for (int i = 1; i < schedule.Count; i++)
            Assert.NotEqual(schedule[i - 1].StartFen, schedule[i].StartFen);
    }

    [Fact]
    public void Paired_GamesShareOpeningInColorSwappedPairs()
    {
        var config = Config(OpeningScheduleMode.Paired, E4(), E5(), D4());
        var schedule = OpeningSchedule.Build(config);

        Assert.Equal(config.Games, schedule.Count);
        for (int i = 0; i + 1 < schedule.Count; i += 2)
        {
            Assert.Equal(schedule[i].StartFen, schedule[i + 1].StartFen);
            Assert.NotEqual(schedule[i].EngineAWhite, schedule[i + 1].EngineAWhite);
        }

        // Consecutive pairs should not reuse the same opening when alternatives exist.
        if (schedule.Count >= 4)
            Assert.NotEqual(schedule[0].StartFen, schedule[2].StartFen);
    }

    [Fact]
    public void ColorsAlternate()
    {
        foreach (OpeningScheduleMode mode in new[] { OpeningScheduleMode.Variety, OpeningScheduleMode.Paired })
        {
            var schedule = OpeningSchedule.Build(Config(mode, E4(), E5(), D4()));
            for (int i = 1; i < schedule.Count; i++)
                Assert.NotEqual(schedule[i - 1].EngineAWhite, schedule[i].EngineAWhite);
        }
    }

    [Fact]
    public void SameSeed_IsReproducible()
    {
        var aConfig = Config(OpeningScheduleMode.Variety, E4(), E5(), D4());
        aConfig.OpeningSeed = 123;
        var bConfig = Config(OpeningScheduleMode.Variety, E4(), E5(), D4());
        bConfig.OpeningSeed = 123;
        var a = OpeningSchedule.Build(aConfig);
        var b = OpeningSchedule.Build(bConfig);

        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].StartFen, b[i].StartFen);
            Assert.Equal(a[i].EngineAWhite, b[i].EngineAWhite);
        }
    }

    [Fact]
    public void DifferentSeeds_CanProduceDifferentSchedules()
    {
        var schedules = new HashSet<string>();
        for (int seed = 1; seed <= 50; seed++)
        {
            var config = Config(OpeningScheduleMode.Variety, E4(), E5(), D4());
            config.OpeningSeed = seed;
            config.Games = 7;
            var schedule = OpeningSchedule.Build(config);
            schedules.Add(string.Join("|", schedule.Select(g => g.StartFen)));
        }

        Assert.True(schedules.Count > 1, "Different seeds should be able to produce different opening schedules");
    }

    [Fact]
    public void CustomOpenings_AreShuffledAndReproducible()
    {
        string[] openings = { E4(), E5(), D4(), E5() }; // duplicate should be deduplicated
        var config = Config(OpeningScheduleMode.Variety, openings);
        config.OpeningSeed = 777;
        config.Games = 8;

        var first = OpeningSchedule.Build(config);
        var secondConfig = Config(OpeningScheduleMode.Variety, openings);
        secondConfig.OpeningSeed = 777;
        secondConfig.Games = 8;
        var second = OpeningSchedule.Build(secondConfig);

        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].StartFen, second[i].StartFen);
            Assert.Equal(first[i].EngineAWhite, second[i].EngineAWhite);
        }

        for (int i = 1; i < first.Count; i++)
            Assert.NotEqual(first[i - 1].StartFen, first[i].StartFen);
    }

}

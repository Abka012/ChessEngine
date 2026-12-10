/// <summary>
/// Sequential probability ratio test settings and results.
/// </summary>
public sealed class SprtSettings
{
    /// <summary>Elo gain assumed by the null hypothesis (H0).</summary>
    public double Elo0 { get; set; }

    /// <summary>Elo gain assumed by the alternative hypothesis (H1).</summary>
    public double Elo1 { get; set; } = 5;

    /// <summary>Probability of accepting H1 when H0 is true.</summary>
    public double Alpha { get; set; } = 0.05;

    /// <summary>Probability of accepting H0 when H1 is true.</summary>
    public double Beta { get; set; } = 0.05;
}

/// <summary>
/// Result of an SPRT calculation for a match.
/// </summary>
public sealed record SprtResult(
    int Games,
    int Wins,
    int Draws,
    int Losses,
    double ScorePercent,
    double Elo,
    double Llr,
    double LowerBound,
    double UpperBound,
    bool Finished,
    bool AcceptAlternative);

/// <summary>
/// Sequential probability ratio test for engine-vs-engine matches.
///
/// The likelihood is modelled as a trinomial (win/draw/loss) using the draw
/// rate observed in the match. This is a practical approximation to the full
/// pentanomial model used by larger testing frameworks and is sufficient for
/// deciding between two engines while games are still being played.
/// </summary>
public static class Sprt
{
    private const double MinProbability = 1e-9;

    /// <summary>Convert an Elo difference into an expected score.</summary>
    public static double ExpectedScore(double elo) =>
        1.0 / (1.0 + Math.Pow(10.0, -elo / 400.0));

    /// <summary>Convert an expected score into an Elo difference.</summary>
    public static double EloFromScore(double score)
    {
        score = Math.Clamp(score, MinProbability, 1.0 - MinProbability);
        return 400.0 * Math.Log10(score / (1.0 - score));
    }

    /// <summary>
    /// Evaluate the SPRT for the current win/draw/loss counts.
    /// </summary>
    public static SprtResult Evaluate(int wins, int draws, int losses, SprtSettings settings)
    {
        int games = wins + draws + losses;
        double score = games > 0 ? (wins + 0.5 * draws) / games : 0.5;
        double elo = EloFromScore(score);

        double upper = Math.Log((1.0 - settings.Beta) / settings.Alpha);
        double lower = Math.Log(settings.Beta / (1.0 - settings.Alpha));

        if (games == 0)
        {
            return new SprtResult(0, 0, 0, 0, 50.0, 0, 0, lower, upper, false, false);
        }

        double drawRate = (double)draws / games;
        double p0 = ExpectedScore(settings.Elo0);
        double p1 = ExpectedScore(settings.Elo1);

        double llr = LogLikelihood(wins, draws, losses, p1, drawRate)
                   - LogLikelihood(wins, draws, losses, p0, drawRate);

        bool acceptAlternative = llr >= upper;
        bool acceptNull = llr <= lower;

        return new SprtResult(
            games, wins, draws, losses,
            score * 100.0, elo, llr, lower, upper,
            acceptAlternative || acceptNull,
            acceptAlternative);
    }

    private static double LogLikelihood(int wins, int draws, int losses,
                                        double expectedScore, double drawRate)
    {
        // Davidson-style split of the expected score into wins and losses at the
        // observed draw rate, with all probabilities kept strictly positive.
        double pWin = Math.Max(MinProbability, expectedScore - drawRate / 2.0);
        double pLoss = Math.Max(MinProbability, 1.0 - expectedScore - drawRate / 2.0);
        double pDraw = Math.Max(MinProbability, drawRate);

        return wins * Math.Log(pWin)
             + draws * Math.Log(pDraw)
             + losses * Math.Log(pLoss);
    }
}

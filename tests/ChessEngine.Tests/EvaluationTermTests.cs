namespace ChessEngine.Tests;

public class EvaluationTermTests
{
    [Fact]
    public void BishopPair_WhiteHasTwoBishops()
    {
        Position pos = Fen.Parse("4k3/8/8/8/8/8/8/2BBK3 w - - 0 1");
        int mg = 0;
        int eg = 0;

        Evaluator.AddBishopPair(pos, ref mg, ref eg);

        Assert.Equal(30, mg);
        Assert.Equal(50, eg);
    }

    [Fact]
    public void BishopPair_BlackHasTwoBishops()
    {
        Position pos = Fen.Parse("2bbk3/8/8/8/8/8/8/4K3 b - - 0 1");
        int mg = 0;
        int eg = 0;

        Evaluator.AddBishopPair(pos, ref mg, ref eg);

        Assert.Equal(-30, mg);
        Assert.Equal(-50, eg);
    }

    [Fact]
    public void Mobility_CentralKnightBeatsRimKnight()
    {
        Position central = Fen.Parse("4k3/8/8/8/3N4/8/8/4K3 w - - 0 1");
        Position rim = Fen.Parse("4k3/8/8/8/8/8/8/N3K3 w - - 0 1");

        (int centralMg, _) = Evaluator.MobilityFor(central, white: true);
        (int rimMg, _) = Evaluator.MobilityFor(rim, white: true);

        Assert.True(centralMg > rimMg);
    }

    [Fact]
    public void PawnStructure_SplitPawnsBeatDoubledPawns()
    {
        Position doubled = Fen.Parse("4k3/8/8/8/8/P7/P7/4K3 w - - 0 1");
        Position split = Fen.Parse("4k3/8/8/8/8/8/PP6/4K3 w - - 0 1");

        (_, int doubledEg) = Evaluator.PawnStructureFor(doubled, white: true);
        (_, int splitEg) = Evaluator.PawnStructureFor(split, white: true);

        Assert.True(splitEg > doubledEg);
    }

    [Fact]
    public void PawnStructure_PassedPawnBeatsBlockedPawn()
    {
        Position passed = Fen.Parse("k6p/8/4P3/8/8/8/8/4K3 w - - 0 1");
        Position blocked = Fen.Parse("k7/4p3/4P3/8/8/8/8/4K3 w - - 0 1");

        (_, int passedEg) = Evaluator.PawnStructureFor(passed, white: true);
        (_, int blockedEg) = Evaluator.PawnStructureFor(blocked, white: true);

        Assert.True(passedEg > blockedEg);
    }

    [Fact]
    public void RookPlacement_OpenFileBeatsClosedFile()
    {
        Position open = Fen.Parse("4k3/8/8/8/8/8/1P6/R3K3 w - - 0 1");
        Position closed = Fen.Parse("4k3/8/8/8/8/8/P7/R3K3 w - - 0 1");

        (int openMg, _) = Evaluator.RookPlacementFor(open, white: true);
        (int closedMg, _) = Evaluator.RookPlacementFor(closed, white: true);

        Assert.True(openMg > closedMg);
    }

    [Fact]
    public void KingSafety_ShieldedKingScoresHigher()
    {
        Position shielded = Fen.Parse("4k3/8/8/8/8/8/3PPP2/4K3 w - - 0 1");
        Position exposed = Fen.Parse("4k3/8/8/8/8/8/8/4K3 w - - 0 1");

        Assert.True(
            Evaluator.KingShieldScore(shielded, white: true) >
            Evaluator.KingShieldScore(exposed, white: true));
    }
}

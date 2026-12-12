namespace ChessEngine.Tests;

public class EvaluatorTests
{
    [Fact]
    public void InitialPosition_EvaluatesToZero()
    {
        Position pos = Fen.Parse(Fen.Initial);

        Assert.Equal(0, Evaluator.Evaluate(pos));
    }

    [Fact]
    public void Evaluation_IsFromSideToMovePerspective()
    {
        Position whiteToMove = Fen.Parse("4k3/8/8/8/8/8/4P3/4K3 w - - 0 1");
        Position blackToMove = Fen.Parse("4k3/8/8/8/8/8/4P3/4K3 b - - 0 1");

        int whiteScore = Evaluator.Evaluate(whiteToMove);
        int blackScore = Evaluator.Evaluate(blackToMove);

        Assert.True(whiteScore > 0);
        Assert.Equal(whiteScore, -blackScore);
    }

    [Theory]
    [InlineData(Fen.Initial, 24)]
    [InlineData("4k3/8/8/8/8/8/4P3/4K3 w - - 0 1", 0)]
    [InlineData("4k3/8/8/8/8/8/4P3/3QK3 w - - 0 1", 4)]
    public void ComputePhase_ReturnsExpectedValue(string fen, int expected)
    {
        Position pos = Fen.Parse(fen);

        Assert.Equal(expected, Evaluator.ComputePhase(pos));
    }

    [Fact]
    public void TaperedKing_PrefersCentralizationInEndgame()
    {
        Position central = Fen.Parse("4k3/8/8/3K4/8/8/8/8 w - - 0 1");
        Position corner = Fen.Parse("4k3/8/8/8/8/8/8/K7 w - - 0 1");

        Assert.True(
            Evaluator.Evaluate(central) > Evaluator.Evaluate(corner),
            "A centralized king should score better than a cornered king in the endgame.");
    }

    [Fact]
    public void TaperedEvaluation_DiffersBetweenMidgameAndEndgame()
    {
        // Midgame-heavy position: two rooks each side, kings far apart.
        Position midgame = Fen.Parse("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");

        // Endgame-heavy position: same kings, only pawns left.
        Position endgame = Fen.Parse("4k3/8/8/8/8/8/8/4K3 w - - 0 1");

        int phaseMidgame = Evaluator.ComputePhase(midgame);
        int phaseEndgame = Evaluator.ComputePhase(endgame);

        Assert.InRange(phaseMidgame, 1, Evaluator.MaxPhase - 1);
        Assert.Equal(0, phaseEndgame);
    }

    [Fact]
    public void KingOpenFilePenalty_RequiresEnemyHeavyPieceOnTheFile()
    {
        // White king on the open e-file; the black rook is on a8, not e8.
        Position rookElsewhere = Fen.Parse(
            "r2k4/ppp2ppp/8/8/8/8/PPP2PPP/R3K3 w - - 0 1");
        // Same, but the black rook is on the e-file, so the king is exposed.
        Position rookOnFile = Fen.Parse(
            "3kr3/ppp2ppp/8/8/8/8/PPP2PPP/R3K3 w - - 0 1");

        Assert.Equal((0, 0), Evaluator.KingAttackFor(rookElsewhere, white: true));
        Assert.Equal((-30, -40), Evaluator.KingAttackFor(rookOnFile, white: true));
    }

    [Fact]
    public void Holes_DoNotCountOccupiedSquares()
    {
        Position empty = Fen.Parse("4k3/8/8/8/8/8/PPP5/4K3 w - - 0 1");
        Position knightOnD2 = Fen.Parse("4k3/8/8/8/8/8/PPPN4/4K3 w - - 0 1");

        (int emptyMg, int emptyEg) = Evaluator.HolesFor(empty, white: true);
        (int knightMg, int knightEg) = Evaluator.HolesFor(knightOnD2, white: true);

        // d2 was an empty, undefended square in the king zone; a piece there
        // is not a hole, so exactly one hole penalty disappears.
        Assert.Equal(emptyMg + 15, knightMg);
        Assert.Equal(emptyEg + 20, knightEg);
    }
}

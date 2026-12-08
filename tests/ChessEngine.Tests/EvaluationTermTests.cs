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

    [Fact]
    public void PieceSafety_HangingQueenIsPenalized()
    {
        Position hanging = Fen.Parse("4k3/8/2p5/3Q4/8/8/8/4K3 w - - 0 1");

        (int mg, int eg) = Evaluator.PieceSafetyScore(hanging, white: true);

        Assert.True(mg <= -900, $"Hanging queen should be heavily penalized, got mg={mg}");
        Assert.True(eg <= -950, $"Hanging queen should be heavily penalized, got eg={eg}");
    }

    [Fact]
    public void PieceSafety_DefendedQueenNotPenalized()
    {
        Position defended = Fen.Parse("4k3/8/2p5/3Q4/8/4N3/8/4K3 w - - 0 1");

        (int mg, int eg) = Evaluator.PieceSafetyScore(defended, white: true);

        Assert.Equal(0, mg);
        Assert.Equal(0, eg);
    }

    [Fact]
    public void PieceSafety_InadequatelyDefendedPieceIsPenalized()
    {
        Position inadequate = Fen.Parse("4k3/8/8/1nP5/3R4/8/8/4K3 w - - 0 1");

        (int mg, int eg) = Evaluator.PieceSafetyScore(inadequate, white: true);

        Assert.True(mg < 0, $"Inadequately defended rook should be penalized, got mg={mg}");
        Assert.True(mg >= -500, $"Penalty should not exceed rook value, got mg={mg}");
    }

    [Fact]
    public void PieceSafety_NotAttackedPieceNotPenalized()
    {
        Position safe = Fen.Parse("4k3/8/8/8/8/3Q4/8/4K3 w - - 0 1");

        (int mg, int eg) = Evaluator.PieceSafetyScore(safe, white: true);

        Assert.Equal(0, mg);
        Assert.Equal(0, eg);
    }

    [Fact]
    public void KingShield_MissingShieldPawnIsPenalized()
    {
        Position exposed = Fen.Parse("4k3/8/8/8/8/8/8/6K1 w - - 0 1");

        (int mg, int eg) = Evaluator.KingShieldFor(exposed, white: true);

        // All 3 shield squares missing → -20 each = -60.
        Assert.True(mg <= -60, $"Missing shield should be penalized, got mg={mg}");
    }

    [Fact]
    public void KingShield_IntactShieldScoresWell()
    {
        Position shielded = Fen.Parse("4k3/8/8/8/8/8/5PPP/6K1 w - - 0 1");

        (int shieldedMg, _) = Evaluator.KingShieldFor(shielded, white: true);
        (int exposedMg, _) = Evaluator.KingShieldFor(
            Fen.Parse("4k3/8/8/8/8/8/8/6K1 w - - 0 1"), white: true);

        Assert.True(shieldedMg > exposedMg, "Intact shield should score higher than exposed king");
    }

    [Fact]
    public void Holes_HoleNearKingIsPenalized()
    {
        Position withHoles = Fen.Parse("4k3/8/8/8/8/8/8/4K3 w - - 0 1");
        Position withoutHoles = Fen.Parse("4k3/8/8/8/8/8/PPP3P/4K3 w - - 0 1");

        (int withHolesMg, _) = Evaluator.HolesFor(withHoles, white: true);
        (int withoutHolesMg, _) = Evaluator.HolesFor(withoutHoles, white: true);

        Assert.True(withHolesMg < withoutHolesMg, "Position with holes should score lower");
    }

    [Fact]
    public void BackwardPawns_BackwardPawnIsPenalized()
    {
        Position backward = Fen.Parse("4k3/8/8/2p5/3P4/8/8/4K3 w - - 0 1");

        (int mg, int eg) = Evaluator.BackwardPawnsFor(backward, white: true);

        Assert.True(mg < 0, $"Backward pawn should be penalized, got mg={mg}");
        Assert.True(mg >= -10, $"Penalty should not exceed backward pawn value, got mg={mg}");
    }

    [Fact]
    public void BackwardPawns_NotBackwardPawnNotPenalized()
    {
        Position notBackward = Fen.Parse("4k3/8/8/2p5/3PP4/8/8/4K3 w - - 0 1");

        (int mg, int eg) = Evaluator.BackwardPawnsFor(notBackward, white: true);

        Assert.Equal(0, mg);
        Assert.Equal(0, eg);
    }

    [Fact]
    public void KingAttack_CastledKingScoresBonus()
    {
        // White king castled on g1, with enough material for phase > 12 (two rooks + queen).
        Position castled = Fen.Parse("4k3/8/8/8/8/8/6K1/R6R w - - 0 1");
        Position centerKing = Fen.Parse("4k3/8/8/8/8/8/4K3/R6R w - - 0 1");

        (int castledMg, _) = Evaluator.KingAttackFor(castled, white: true);
        (int centerMg, _) = Evaluator.KingAttackFor(centerKing, white: true);

        // Castled king should score higher than center king (phase = 5 > ... wait, phase = 2*2+4 = 8, still not > 12)
        // Let me add a queen too.
        Position castledQ = Fen.Parse("4k3/8/8/8/8/8/6K1/R3Q2R w - - 0 1");
        Position centerQ = Fen.Parse("4k3/8/8/8/8/8/4K3/R3Q2R w - - 0 1");

        (int castledQMg, _) = Evaluator.KingAttackFor(castledQ, white: true);
        (int centerQMg, _) = Evaluator.KingAttackFor(centerQ, white: true);

        Assert.True(castledQMg > centerQMg, $"Castled king should score higher, castled={castledQMg} center={centerQMg}");
    }

    [Fact]
    public void KingAttack_ZoneControlBonus()
    {
        // White queen on d7 attacks squares around black king on e8 (e7, d8, c8, c7, c6, d6, e6).
        Position attacking = Fen.Parse("4k3/8/8/3Q4/8/8/8/4K3 w - - 0 1");
        Position notAttacking = Fen.Parse("4k3/8/8/8/3Q4/8/8/4K3 w - - 0 1");

        (int attackingMg, _) = Evaluator.KingAttackFor(attacking, white: true);
        (int notAttackingMg, _) = Evaluator.KingAttackFor(notAttacking, white: true);

        Assert.True(attackingMg > notAttackingMg, "Attacking king zone should score higher");
    }

    [Fact]
    public void KingAttack_PawnStormBonus()
    {
        // White pawns advanced on kingside (same side as black king on e8, files >= 4).
        Position storm = Fen.Parse("4k3/8/8/8/4PPP2/8/8/4K3 w - - 0 1");
        Position noStorm = Fen.Parse("4k3/8/8/8/8/8/8/4K3 w - - 0 1");

        (int stormMg, _) = Evaluator.KingAttackFor(storm, white: true);
        (int noStormMg, _) = Evaluator.KingAttackFor(noStorm, white: true);

        Assert.True(stormMg > noStormMg, "Pawn storm should score higher");
    }

    [Fact]
    public void KingAttack_OwnKingInOpenFilePenalty()
    {
        // White king on e-file (open), black rook on e-file → penalty for white.
        Position openFile = Fen.Parse("4k3/8/8/4r3/8/8/8/4K3 w - - 0 1");

        (int mg, _) = Evaluator.KingAttackFor(openFile, white: true);

        // White king on open e-file, black rook attacks → penalty for white.
        Assert.True(mg < 0, $"Own king in open file should be penalized, got mg={mg}");
    }

    [Fact]
    public void Mobility_ForwardMobilityWeighted()
    {
        // White knight on d4 (rank 4, own half) vs white knight on d5 (rank 5, enemy half).
        Position ownHalf = Fen.Parse("8/8/8/8/3N4/8/8/4K3 w - - 0 1");
        Position enemyHalf = Fen.Parse("8/8/8/3N4/8/8/8/4K3 w - - 0 1");

        (int ownHalfMg, _) = Evaluator.MobilityFor(ownHalf, white: true);
        (int enemyHalfMg, _) = Evaluator.MobilityFor(enemyHalf, white: true);

        Assert.True(enemyHalfMg > ownHalfMg, "Forward mobility should score higher");
    }

    [Fact]
    public void Outpost_KnightOnOutpostScoresHigher()
    {
        // White knight on d5 protected by pawn on c4, no black pawn can attack d5.
        Position outpost = Fen.Parse("4k3/8/8/3N4/2P5/8/8/4K3 w - - 0 1");
        Position notOutpost = Fen.Parse("4k3/8/8/8/3N4/8/8/4K3 w - - 0 1");

        (int outpostMg, _) = Evaluator.OutpostsFor(outpost, white: true);
        (int notOutpostMg, _) = Evaluator.OutpostsFor(notOutpost, white: true);

        Assert.True(outpostMg > notOutpostMg, "Knight on outpost should score higher");
    }

    [Fact]
    public void Outpost_NotOutpostScoresZero()
    {
        // White knight on d5 with no pawn protection.
        Position noOutpost = Fen.Parse("4k3/8/8/8/3N4/8/8/4K3 w - - 0 1");

        (int mg, int eg) = Evaluator.OutpostsFor(noOutpost, white: true);

        Assert.Equal(0, mg);
        Assert.Equal(0, eg);
    }

    [Fact]
    public void Outpost_AdvancedOutpostNearEnemyKingScoresHigher()
    {
        // White knight on f7, protected by pawn on g6, black king on g8.
        // f7 is advanced and adjacent to king → strongest bonus.
        Position nearKing = Fen.Parse("4k2/5N2/6P1/8/8/8/8/4K3 w - - 0 1");
        Position farFromKing = Fen.Parse("4k3/8/8/3N4/2P5/8/8/4K3 w - - 0 1");

        (int nearKingMg, _) = Evaluator.OutpostsFor(nearKing, white: true);
        (int farFromKingMg, _) = Evaluator.OutpostsFor(farFromKing, white: true);

        Assert.True(nearKingMg > farFromKingMg, "Outpost near enemy king should score higher");
    }
}

namespace ChessEngine.Tests;

public class PerftTests
{
    [Theory]
    [InlineData(Fen.Initial, 1, 20UL)]
    [InlineData(Fen.Initial, 2, 400UL)]
    [InlineData(Fen.Initial, 3, 8902UL)]
    [InlineData(Fen.Initial, 5, 4865609UL)]
    [InlineData(Fen.Kiwipete, 1, 48UL)]
    [InlineData(Fen.Kiwipete, 2, 2039UL)]
    [InlineData(Fen.Kiwipete, 4, 4085603UL)]
    [InlineData("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1", 5, 674624UL)]
    public void Perft_ReturnsKnownNodeCounts(string fen, int depth, ulong expected)
    {
        Position pos = Fen.Parse(fen);

        Assert.Equal(expected, Perft.Run(pos, depth));
        pos.Validate();
    }
}

namespace ChessEngine.Tests;

public class PerftTests
{
    [Theory]
    [InlineData(Fen.Initial, 1, 20UL)]
    [InlineData(Fen.Initial, 2, 400UL)]
    [InlineData(Fen.Initial, 3, 8902UL)]
    [InlineData(Fen.Kiwipete, 1, 48UL)]
    [InlineData(Fen.Kiwipete, 2, 2039UL)]
    public void Perft_ReturnsKnownNodeCounts(string fen, int depth, ulong expected)
    {
        Position pos = Fen.Parse(fen);

        Assert.Equal(expected, Perft.Run(pos, depth));
        pos.Validate();
    }
}

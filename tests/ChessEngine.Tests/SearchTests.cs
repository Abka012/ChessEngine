namespace ChessEngine.Tests;

public class SearchTests
{
    [Theory]
    [InlineData("q3k3/8/8/8/8/8/8/R3K3 w - - 0 1", 578)]
    [InlineData("4k3/3p4/8/8/8/8/8/3QK3 w - - 0 1", 844)]
    [InlineData("k7/4P3/8/8/8/8/8/4K3 w - - 0 1", 970)]
    [InlineData("4k3/8/8/8/8/8/4P3/4K3 b - - 0 1", -115)]
    public void Quiescence_ReturnsExpectedScore(string fen, int expected)
    {
        Position pos = Fen.Parse(fen);
        string before = Fen.Write(pos);

        // depth 0 -> Negamax immediately calls Quiescence
        int score = AlphaBetaSearch.Search(pos, 0);

        Assert.Equal(expected, score);
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Theory]
    [InlineData(1, 145)]
    [InlineData(2, 115)]
    [InlineData(3, 145)]
    [InlineData(4, 115)]
    public void Search_ReturnsExpectedScoreAtDepth(int depth, int expected)
    {
        Position pos = Fen.Parse("4k3/8/8/8/8/8/4P3/4K3 w - - 0 1");
        string before = Fen.Write(pos);

        int score = AlphaBetaSearch.Search(pos, depth);

        Assert.Equal(expected, score);
        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }

    [Fact]
    public void Search_DoesNotMutateInitialPosition()
    {
        Position pos = Fen.Parse(Fen.Initial);
        string before = Fen.Write(pos);

        AlphaBetaSearch.Search(pos, 3);

        Assert.Equal(before, Fen.Write(pos));
        pos.Validate();
    }
}

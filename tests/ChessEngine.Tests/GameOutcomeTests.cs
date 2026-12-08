namespace ChessEngine.Tests;

public class GameOutcomeTests
{
    [Theory]
    [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", true, "0-1")]
    [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR b KQkq - 0 1", true, "1-0")]
    [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", false, "1/2-1/2")]
    [InlineData("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR b KQkq - 0 1", false, "1/2-1/2")]
    public void Result_MatesSideToMove(string fen, bool inCheck, string expected)
    {
        Position pos = Fen.Parse(fen);
        string result = GameOutcome.Result(pos, inCheck);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void FromPlayerPerspective_WhiteWin()
    {
        Assert.Equal("You win.", GameOutcome.FromPlayerPerspective("1-0", true));
        Assert.Equal("You lose.", GameOutcome.FromPlayerPerspective("1-0", false));
    }

    [Fact]
    public void FromPlayerPerspective_BlackWin()
    {
        Assert.Equal("You lose.", GameOutcome.FromPlayerPerspective("0-1", true));
        Assert.Equal("You win.", GameOutcome.FromPlayerPerspective("0-1", false));
    }

    [Fact]
    public void FromPlayerPerspective_Draw()
    {
        Assert.Equal("Draw.", GameOutcome.FromPlayerPerspective("1/2-1/2", true));
        Assert.Equal("Draw.", GameOutcome.FromPlayerPerspective("1/2-1/2", false));
    }
}

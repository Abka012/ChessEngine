namespace ChessEngine.Tests;

public class UciOutputTests
{
    [Fact]
    public void FormatInfo_UsesIntegerMilliseconds()
    {
        var result = new SearchResult
        {
            Depth = 5,
            SelDepth = 9,
            Score = 12,
            Nodes = 1000,
            Elapsed = TimeSpan.FromMilliseconds(123.456),
            PrincipalVariation = "e2e4 e7e5",
        };

        string line = UciLoop.FormatInfo(result);

        Assert.Contains("time 123 ", line);
        Assert.DoesNotContain("123.456", line);
        Assert.Contains("seldepth 9", line);
        Assert.Contains("nps ", line);
    }
}

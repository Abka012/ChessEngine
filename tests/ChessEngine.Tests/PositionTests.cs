namespace ChessEngine.Tests;

public class PositionTests
{
    [Theory]
    [InlineData(Fen.Initial)]
    [InlineData(Fen.Kiwipete)]
    public void MakeUnmake_RestoresPosition(string fen)
    {
        Position pos = Fen.Parse(fen);
        string before = Fen.Write(pos);

        Span<Move> moves = stackalloc Move[256];
        int n = LegalMoveGenerator.Generate(pos, moves);

        for (int i = 0; i < n; i++)
        {
            Move move = moves[i];

            pos.MakeMove(move);
            pos.Validate();

            pos.UnmakeMove(move);
            pos.Validate();

            Assert.Equal(before, Fen.Write(pos));
        }
    }

    [Fact]
    public void Fen_InitialPositionRoundTrips()
    {
        Position pos = Fen.Parse(Fen.Initial);

        Assert.Equal(Fen.Initial, Fen.Write(pos));
    }
}

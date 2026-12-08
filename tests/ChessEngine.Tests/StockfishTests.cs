namespace ChessEngine.Tests;

public class StockfishTests
{
    [Fact]
    public void Stockfish_LiveUci_ReturnsLegalMove()
    {
        UciEngine engine;
        try
        {
            engine = UciEngine.CreateFromDefaultLocation();
        }
        catch (FileNotFoundException)
        {
            // Stockfish not installed on this machine; skip live test.
            return;
        }

        using (engine)
        {
            engine.Uci();
            engine.IsReadySync();

            string bestmove = engine.Go(Fen.Initial, movetime: 100);
            string moveUci = bestmove.Split(' ')[0];

            Position pos = Fen.Parse(Fen.Initial);
            Move move = Move.FromUci(moveUci, pos);

            Span<Move> legal = stackalloc Move[256];
            int n = LegalMoveGenerator.Generate(pos, legal);
            bool isLegal = false;
            for (int i = 0; i < n; i++)
            {
                if (legal[i].From == move.From &&
                    legal[i].To == move.To &&
                    (!move.IsPromotion || legal[i].PromotionPieceIndex == move.PromotionPieceIndex))
                {
                    isLegal = true;
                    break;
                }
            }

            Assert.True(isLegal, $"Stockfish returned illegal move: {moveUci}");
        }
    }
}

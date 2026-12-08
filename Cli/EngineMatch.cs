internal static class EngineMatch
{
    public static void RunEngineVsStockfish()
    {
        UciEngine? stockfish = null;
        try
        {
            stockfish = UciEngine.CreateFromDefaultLocation();
            stockfish.Uci();
            stockfish.IsReadySync();
            Console.WriteLine($"Connected to Stockfish: {stockfish.EngineName}");
        }
        catch (FileNotFoundException ex)
        {
            Console.WriteLine($"Stockfish not found: {ex.Message}");
            Console.WriteLine("Set CHESS_ENGINE_STOCKFISH to your Stockfish binary path.");
            Console.WriteLine("Example: export CHESS_ENGINE_STOCKFISH=/path/to/stockfish");
            return;
        }

        using (stockfish)
        {
            Console.Write("Games per color (default 2): ");
            string? gamesInput = Console.ReadLine();
            int gamesPerColor = int.TryParse(gamesInput, out int g) ? g : 2;

            Console.Write("Engine search depth (default 3): ");
            string? depthInput = Console.ReadLine();
            int depth = int.TryParse(depthInput, out int d) ? d : 3;

            var allGames = new List<GameRecord>();
            int engineWins = 0, stockfishWins = 0, draws = 0;

            // Engine as white
            for (int i = 0; i < gamesPerColor; i++)
            {
                Console.WriteLine($"\n--- Game {i + 1}/{gamesPerColor}: My Engine (white) vs Stockfish (black) ---");
                var game = PlayGame(engineIsWhite: true, stockfish, depth, "My Engine", stockfish.EngineName);
                if (game.Result == "1-0") engineWins++;
                else if (game.Result == "0-1") stockfishWins++;
                else draws++;
                allGames.Add(game);
            }

            // Stockfish as white
            for (int i = 0; i < gamesPerColor; i++)
            {
                Console.WriteLine($"\n--- Game {gamesPerColor + i + 1}/{gamesPerColor * 2}: Stockfish (white) vs My Engine (black) ---");
                var game = PlayGame(engineIsWhite: false, stockfish, depth, stockfish.EngineName, "My Engine");
                if (game.Result == "0-1") engineWins++;
                else if (game.Result == "1-0") stockfishWins++;
                else draws++;
                allGames.Add(game);
            }

            Console.WriteLine("\n=== Match Results ===");
            Console.WriteLine($"My Engine wins:   {engineWins}");
            Console.WriteLine($"Stockfish wins:   {stockfishWins}");
            Console.WriteLine($"Draws:             {draws}");

            // Print all game records at the end
            Console.WriteLine("\n=== All Games ===");
            for (int i = 0; i < allGames.Count; i++)
            {
                Console.WriteLine($"\n--- Game {i + 1}: {allGames[i].WhiteName} (white) vs {allGames[i].BlackName} (black) ---");
                GameRecordPrinter.Print(allGames[i]);
            }
        }
    }

    static GameRecord PlayGame(bool engineIsWhite, UciEngine stockfish, int depth, string whiteName, string blackName)
    {
        Position pos = Fen.Parse(Fen.Initial);
        var uciMoves = new List<string>();

        for (int ply = 0; ply < 300; ply++) // safety cap
        {
            Console.WriteLine(PositionPrinter.Render(pos));

            bool engineToMove = pos.WhiteToMove == engineIsWhite;

            Move move;
            if (engineToMove)
            {
                Console.WriteLine($"{whiteName} thinking...");
                move = AlphaBetaSearch.BestMove(pos, depth);
                Console.WriteLine($"{whiteName} plays: {move.ToUci()}");
            }
            else
            {
                Console.WriteLine($"{blackName} thinking...");
                string uci = stockfish.Go(Fen.Write(pos), movetime: 200);
                string[] parts = uci.Split(' ');
                move = Move.FromUci(parts[0], pos);
                Console.WriteLine($"{blackName} plays: {move.ToUci()}");
            }

            uciMoves.Add(move.ToUci());

            // Verify legality
            Span<Move> legal = stackalloc Move[256];
            int n = LegalMoveGenerator.Generate(pos, legal);
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                if (legal[i].From == move.From && legal[i].To == move.To &&
                    (!move.IsPromotion || legal[i].PromotionPieceIndex == move.PromotionPieceIndex))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Console.WriteLine("Illegal move received! Game aborted.");
                return new GameRecord(whiteName, blackName, "1/2-1/2", uciMoves, Fen.Write(pos));
            }

            pos.MakeMove(move);
            pos.Validate();

            Span<Move> next = stackalloc Move[256];
            int nextN = LegalMoveGenerator.Generate(pos, next);
            if (nextN == 0)
            {
                Console.WriteLine(PositionPrinter.Render(pos));
                bool inCheck = GameOutcome.IsInCheck(pos);
                string result = GameOutcome.Result(pos, inCheck);

                Console.WriteLine(inCheck ? "Checkmate!" : "Stalemate!");
                Console.WriteLine($"Result: {result}");
                return new GameRecord(whiteName, blackName, result, uciMoves, Fen.Write(pos));
            }
        }

        Console.WriteLine("Move cap reached — draw.");
        return new GameRecord(whiteName, blackName, "1/2-1/2", uciMoves, Fen.Write(pos));
    }
}

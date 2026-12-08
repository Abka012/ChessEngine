using System.Numerics;
using ChessEngine.Pgn;

internal class Program
{
    static void Main()
    {
        Console.WriteLine("=== Chess Engine ===");
        Console.WriteLine("1. Watch engine vs Stockfish (live)");
        Console.WriteLine("2. Play against your engine");
        Console.WriteLine("3. Exit");
        Console.Write("Choose an option: ");

        string? choice = Console.ReadLine();

        switch (choice)
        {
            case "1":
                RunEngineVsStockfish();
                break;
            case "2":
                RunHumanVsEngine();
                break;
            default:
                Console.WriteLine("Goodbye.");
                break;
        }
    }

    #region Engine vs Stockfish

    static void RunEngineVsStockfish()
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
                PrintGameRecord(allGames[i]);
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
                bool inCheck = IsInCheck(pos);
                string result = inCheck
                    ? (pos.WhiteToMove == engineIsWhite ? "0-1" : "1-0")
                    : "1/2-1/2";

                Console.WriteLine(inCheck ? "Checkmate!" : "Stalemate!");
                Console.WriteLine($"Result: {result}");
                return new GameRecord(whiteName, blackName, result, uciMoves, Fen.Write(pos));
            }
        }

        Console.WriteLine("Move cap reached — draw.");
        return new GameRecord(whiteName, blackName, "1/2-1/2", uciMoves, Fen.Write(pos));
    }

    static void PrintGameRecord(GameRecord record)
    {
        Console.WriteLine("\n=== Game Record ===");
        Console.WriteLine($"FEN: {record.FinalFen}");
        Console.WriteLine();

        try
        {
            Console.WriteLine(PgnWriter.WriteGame(
                record.WhiteName,
                record.BlackName,
                record.Result,
                record.UciMoves));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"PGN generation failed: {ex.Message}");
        }
    }

    #endregion

    #region Human vs Engine

    static void RunHumanVsEngine()
    {
        Console.Write("Play as (w)hite or (b)lack? ");
        string? colorInput = Console.ReadLine();
        bool humanIsWhite = string.Equals(colorInput, "w", StringComparison.OrdinalIgnoreCase)
                           || string.IsNullOrWhiteSpace(colorInput);

        Console.Write("Engine search depth (default 3): ");
        string? depthInput = Console.ReadLine();
        int depth = int.TryParse(depthInput, out int d) ? d : 3;

        string whiteName = humanIsWhite ? "You" : "My Engine";
        string blackName = humanIsWhite ? "My Engine" : "You";

        Position pos = Fen.Parse(Fen.Initial);
        var uciMoves = new List<string>();

        for (int ply = 0; ply < 300; ply++)
        {
            Console.WriteLine(PositionPrinter.Render(pos));

            bool humanToMove = pos.WhiteToMove == humanIsWhite;

            if (humanToMove)
            {
                Console.Write("Your move (UCI, e.g. e2e4) or 'quit': ");
                string? input = Console.ReadLine();
                if (input == null)
                {
                    Console.WriteLine("Input ended. Game abandoned.");
                    return;
                }
                if (string.Equals(input, "quit", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("Game abandoned.");
                    return;
                }

                Move move;
                try
                {
                    move = Move.FromUci(input, pos);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Invalid move: {ex.Message}");
                    ply--;
                    continue;
                }

                Span<Move> legal = stackalloc Move[256];
                int n = LegalMoveGenerator.Generate(pos, legal);
                bool found = false;
                for (int i = 0; i < n; i++)
                {
                    if (legal[i].From == move.From && legal[i].To == move.To &&
                        (!move.IsPromotion || legal[i].PromotionPieceIndex == move.PromotionPieceIndex))
                    {
                        move = legal[i];
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    Console.WriteLine("Illegal move. Try again.");
                    ply--;
                    continue;
                }

                uciMoves.Add(move.ToUci());

                pos.MakeMove(move);
                pos.Validate();

                Span<Move> next = stackalloc Move[256];
                int nextN = LegalMoveGenerator.Generate(pos, next);
                if (nextN == 0)
                {
                    Console.WriteLine(PositionPrinter.Render(pos));
                    bool inCheck = IsInCheck(pos);
                    Console.WriteLine(inCheck ? "Checkmate! You lose." : "Stalemate! Draw.");

                    var record = new GameRecord(
                        whiteName, blackName,
                        inCheck ? "0-1" : "1/2-1/2",
                        uciMoves, Fen.Write(pos));
                    PrintGameRecord(record);
                    return;
                }
            }
            else
            {
                Console.WriteLine("Engine thinking...");
                Move engineMove = AlphaBetaSearch.BestMove(pos, depth);
                Console.WriteLine($"Engine plays: {engineMove.ToUci()}");

                uciMoves.Add(engineMove.ToUci());

                pos.MakeMove(engineMove);
                pos.Validate();

                Span<Move> next = stackalloc Move[256];
                int nextN = LegalMoveGenerator.Generate(pos, next);
                if (nextN == 0)
                {
                    Console.WriteLine(PositionPrinter.Render(pos));
                    bool inCheck = IsInCheck(pos);
                    Console.WriteLine(inCheck ? "Checkmate! You win." : "Stalemate! Draw.");

                    var record = new GameRecord(
                        whiteName, blackName,
                        inCheck ? "1-0" : "1/2-1/2",
                        uciMoves, Fen.Write(pos));
                    PrintGameRecord(record);
                    return;
                }
            }
        }

        Console.WriteLine("Move cap reached — draw.");
        var drawRecord = new GameRecord(
            whiteName, blackName, "1/2-1/2", uciMoves, Fen.Write(pos));
        PrintGameRecord(drawRecord);
    }

    #endregion

    #region Helpers

    static bool IsInCheck(Position pos)
    {
        bool white = pos.WhiteToMove;
        int kingSq = BitOperations.TrailingZeroCount(
            pos.Pieces[(int)(white ? Piece.WhiteKing : Piece.BlackKing)]);
        int them = white ? 1 : 0;
        ulong enemyRQ = pos.Pieces[(int)(them == 0 ? Piece.WhiteRook : Piece.BlackRook)]
                     | pos.Pieces[(int)(them == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        ulong enemyBQ = pos.Pieces[(int)(them == 0 ? Piece.WhiteBishop : Piece.BlackBishop)]
                     | pos.Pieces[(int)(them == 0 ? Piece.WhiteQueen : Piece.BlackQueen)];
        ulong enemyKnights = pos.Pieces[(int)(them == 0 ? Piece.WhiteKnight : Piece.BlackKnight)];
        ulong enemyKing = pos.Pieces[(int)(them == 0 ? Piece.WhiteKing : Piece.BlackKing)];
        ulong enemyPawns = pos.Pieces[(int)(them == 0 ? Piece.WhitePawn : Piece.BlackPawn)];

        ulong occ = pos.AllOccupied;

        if ((Attacks.Pawn[1 - them, kingSq] & enemyPawns) != 0) return true;
        if ((Attacks.Knight[kingSq] & enemyKnights) != 0) return true;
        if ((Attacks.King[kingSq] & enemyKing) != 0) return true;
        if ((Magic.BishopAttacks(kingSq, occ) & enemyBQ) != 0) return true;
        if ((Magic.RookAttacks(kingSq, occ) & enemyRQ) != 0) return true;

        return false;
    }

    #endregion

    #region GameRecord

    sealed record GameRecord(
        string WhiteName,
        string BlackName,
        string Result,
        List<string> UciMoves,
        string FinalFen);

    #endregion
}

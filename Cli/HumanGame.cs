using ChessEngine.OpeningBook;

/// <summary>
/// Human vs engine interactive game mode. Prompts for color, depth, and moves.
/// Displays the board and PGN after the game ends.
/// </summary>
internal static class HumanGame
{
    /// <summary>
    /// Run an interactive game where a human plays against the engine.
    /// </summary>
    public static void RunHumanVsEngine()
    {
        Console.Write("Play as (w)hite or (b)lack? ");
        string? colorInput = Console.ReadLine();
        bool humanIsWhite = string.Equals(colorInput, "w", StringComparison.OrdinalIgnoreCase)
                           || string.IsNullOrWhiteSpace(colorInput);

        Console.Write("Engine search depth (default 3): ");
        string? depthInput = Console.ReadLine();
        int depth = int.TryParse(depthInput, out int d) ? d : 3;

        OpeningBook? book = null;
        string? bookPath = OpeningBook.LoadDefault();
        if (bookPath is not null)
        {
            book = new OpeningBook();
            book.Load(bookPath);
            Console.WriteLine($"Opening book: loaded {book.Count} entries from {bookPath}");
        }

        string whiteName = humanIsWhite ? "You" : "My Engine";
        string blackName = humanIsWhite ? "My Engine" : "You";

        Position pos = Fen.Parse(Fen.Initial);
        var uciMoves = new List<string>();

        // Allocate move spans once outside the loop to avoid CA2014 (potential
        // stack overflow from repeated stackalloc inside a loop).
        Span<Move> legal = stackalloc Move[256];
        Span<Move> next = stackalloc Move[256];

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

                int nextN = LegalMoveGenerator.Generate(pos, next);
                if (nextN == 0)
                {
                    Console.WriteLine(PositionPrinter.Render(pos));
                    bool inCheck = GameOutcome.IsInCheck(pos);
                    string result = GameOutcome.Result(pos, inCheck);

                    Console.WriteLine(inCheck ? "Checkmate!" : "Stalemate!");
                    Console.WriteLine($"Result: {result} ({GameOutcome.FromPlayerPerspective(result, humanIsWhite)})");

                    var record = new GameRecord(
                        whiteName, blackName,
                        result, uciMoves, Fen.Write(pos));
                    GameRecordPrinter.Print(record);
                    return;
                }
            }
            else
            {
                Console.WriteLine("Engine thinking...");
                Move engineMove = Search.BestMove(pos, depth, book);
                Console.WriteLine($"Engine plays: {engineMove.ToUci()}");

                uciMoves.Add(engineMove.ToUci());

                pos.MakeMove(engineMove);
                pos.Validate();

                int nextN = LegalMoveGenerator.Generate(pos, next);
                if (nextN == 0)
                {
                    Console.WriteLine(PositionPrinter.Render(pos));
                    bool inCheck = GameOutcome.IsInCheck(pos);
                    string result = GameOutcome.Result(pos, inCheck);

                    Console.WriteLine(inCheck ? "Checkmate!" : "Stalemate!");
                    Console.WriteLine($"Result: {result} ({GameOutcome.FromPlayerPerspective(result, humanIsWhite)})");

                    var record = new GameRecord(
                        whiteName, blackName,
                        result, uciMoves, Fen.Write(pos));
                    GameRecordPrinter.Print(record);
                    return;
                }
            }
        }

        Console.WriteLine("Move cap reached — draw.");
        var drawRecord = new GameRecord(
            whiteName, blackName, "1/2-1/2", uciMoves, Fen.Write(pos));
        GameRecordPrinter.Print(drawRecord);
    }
}

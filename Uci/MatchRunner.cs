using System.Numerics;

public sealed class MatchResult
{
    public int EngineAWins;
    public int EngineBWins;
    public int Draws;
    public int TotalGames;
    public string EngineAName = "";
    public string EngineBName = "";

    public double EngineAScore => EngineAWins + 0.5 * Draws;
    public double EngineBScore => EngineBWins + 0.5 * Draws;
}

public sealed class MatchRunner
{
    private readonly UciEngine _engineA;
    private readonly UciEngine _engineB;
    private readonly int _gamesPerColor;
    private readonly int _timeMs;

    public MatchRunner(UciEngine engineA, UciEngine engineB, int gamesPerColor = 2, int timeMs = 1000)
    {
        _engineA = engineA;
        _engineB = engineB;
        _gamesPerColor = gamesPerColor;
        _timeMs = timeMs;
    }

    public MatchResult Run()
    {
        var result = new MatchResult
        {
            EngineAName = _engineA.EngineName,
            EngineBName = _engineB.EngineName,
        };

        // Engine A as white
        for (int i = 0; i < _gamesPerColor; i++)
        {
            var game = PlayGame(_engineA, _engineB, Fen.Initial, _timeMs);
            result.TotalGames++;
            if (game.WhiteWin) result.EngineAWins++;
            else if (game.BlackWin) result.EngineBWins++;
            else result.Draws++;
        }

        // Engine B as white
        for (int i = 0; i < _gamesPerColor; i++)
        {
            var game = PlayGame(_engineB, _engineA, Fen.Initial, _timeMs);
            result.TotalGames++;
            if (game.WhiteWin) result.EngineBWins++;
            else if (game.BlackWin) result.EngineAWins++;
            else result.Draws++;
        }

        return result;
    }

    private static GameResult PlayGame(UciEngine whiteEngine, UciEngine blackEngine, string fen, int timeMs)
    {
        Position pos = Fen.Parse(fen);
        whiteEngine.UciNewGame();
        blackEngine.UciNewGame();

        Span<Move> legal = stackalloc Move[256];
        Span<Move> next = stackalloc Move[256];

        for (int ply = 0; ply < 500; ply++) // safety cap
        {
            UciEngine engine = pos.WhiteToMove ? whiteEngine : blackEngine;

            string bestmove = engine.Go(
                Fen.Write(pos),
                wtime: timeMs,
                btime: timeMs,
                movetime: timeMs / 2);

            string[] parts = bestmove.Split(' ');
            string moveUci = parts[0];

            Move move = Move.FromUci(moveUci, pos);

            // Verify the move is legal
            int n = LegalMoveGenerator.Generate(pos, legal);
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                if (legal[i] == move)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
                break; // Engine sent illegal move — game over

            pos.MakeMove(move);
            pos.Validate();

            // Check game end
            int nextN = LegalMoveGenerator.Generate(pos, next);
            if (nextN == 0)
            {
                bool inCheck = IsInCheck(pos);
                if (inCheck)
                {
                    // Side to move is checkmated — opponent wins
                    return new GameResult { WhiteWin = !pos.WhiteToMove, BlackWin = pos.WhiteToMove };
                }
                return new GameResult { WhiteWin = false, BlackWin = false }; // stalemate
            }
        }

        return new GameResult { WhiteWin = false, BlackWin = false }; // draw by move cap
    }

    private static bool IsInCheck(Position pos)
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

    private sealed class GameResult
    {
        public bool WhiteWin;
        public bool BlackWin;
    }
}

using System.Numerics;

public static class Zobrist
{
    // [piece][square] — 12 piece types × 64 squares
    public static readonly ulong[] Piece = new ulong[12 * 64];

    // Side to move
    public static readonly ulong SideToMove;

    // Castling rights — indexed by (int)CastlingRights (0..15)
    public static readonly ulong[] Castling = new ulong[16];

    // En passant file — indexed 0..7 (file), -1 means none
    public static readonly ulong[] EnPassantFile = new ulong[8];

    static Zobrist()
    {
        // Deterministic seed so the book is stable across runs.
        // Use a fixed seed rather than Random so the same position always hashes to the same key.
        uint seed = 0x9E3779B9;

        for (int i = 0; i < Piece.Length; i++)
            Piece[i] = Next(ref seed);

        SideToMove = Next(ref seed);

        for (int i = 0; i < Castling.Length; i++)
            Castling[i] = Next(ref seed);

        for (int i = 0; i < EnPassantFile.Length; i++)
            EnPassantFile[i] = Next(ref seed);
    }

    private static ulong Next(ref uint seed)
    {
        // xorshift32 — fast, decent distribution, deterministic.
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        return seed;
    }

    public static ulong Hash(Position pos)
    {
        ulong key = 0;

        for (int p = 0; p < 12; p++)
        {
            ulong bb = pos.Pieces[p];
            while (bb != 0)
            {
                int sq = BitOperations.TrailingZeroCount(bb);
                bb &= bb - 1;
                key ^= Piece[p * 64 + sq];
            }
        }

        if (pos.WhiteToMove)
            key ^= SideToMove;

        key ^= Castling[(int)pos.Castling];

        if (pos.EpSquare >= 0)
            key ^= EnPassantFile[pos.EpSquare & 7];

        return key;
    }
}

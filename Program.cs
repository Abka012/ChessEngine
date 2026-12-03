// Print the bitboard
static void PrintBitBoard(ulong board){
    for (int rank = 7; rank >= 0; rank--)
    {
        Console.Write($"{rank + 1}  "); // 8 down to 1
        for (int file = 0; file < 8; file++)
        {
            int square = rank * 8 + file; // A1 = bit 0, H8 = bit 63
            Console.Write((board & (1UL << square)) != 0 ? "1 " : ". ");
        }
        Console.WriteLine();
    }
    Console.WriteLine("   A B C D E F G H");   
}

Bitboard bitboard = new Bitboard();

PrintBitBoard(bitboard.GetBoard());

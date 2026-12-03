using System.Numerics;

// Generates Pseudo-legal moves
public class MoveGenerator
{
    private const ulong FileA = 0x0101010101010101UL;
    private const ulong FileB = 0x0202020202020202UL;
    private const ulong FileC = 0x0303030303030303UL;
    private const ulong FileD = 0x0404040404040404UL;
    private const ulong FileE = 0x0505050505050505UL;
    private const ulong FileF = 0x0606060606060606UL;
    private const ulong FileG = 0x0707070707070707UL;
    private const ulong FileH = 0x0808080808080808UL;

    // TODO: Implement piece generation methods here.
    
    // Generates the attack squares for a knight.
    public static class KnightMoves
    {
        public static ulong GetKnightAttacks(int square)
        {
            // Start with an empty bitboard.
            ulong attacks = 0UL;
    
            // Get the current square's coordinates.
            int file = square % 8;
            int rank = square / 8;
    
            // Knight movement patterns.
            int[] fileOffsets =
            {
                1, 2, 2, 1, -1, -2, -2, -1
            };
    
            int[] rankOffsets =
            {
                2, 1, -1, -2, -2, -1, 1, 2
            };
    
            // Check all 8 possible knight moves.
            for (int i = 0; i < 8; i++)
            {
                int targetFile = file + fileOffsets[i];
                int targetRank = rank + rankOffsets[i];
    
                // Skip moves outside the board.
                if (targetFile < 0 || targetFile >= 8 ||
                    targetRank < 0 || targetRank >= 8)
                {
                    continue;
                }
    
                // Convert coordinates into square index.
                int targetSquare = targetRank * 8 + targetFile;
    
                // Add the destination square to the bitboard.
                attacks |= 1UL << targetSquare;
            }
    
            return attacks;
        }
    }
}
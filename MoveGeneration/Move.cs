using System;
using System.Text;

public enum MoveFlag : byte
{
    Quiet                = 0,
    DoublePawnPush       = 1,
    KingsideCastle       = 2,
    QueensideCastle      = 3,
    Capture              = 4,
    EnPassant            = 5,
    PromoteKnight        = 8,
    PromoteBishop        = 9,
    PromoteRook          = 10,
    PromoteQueen         = 11,
    PromoCaptureKnight   = 12,
    PromoCaptureBishop   = 13,
    PromoCaptureRook     = 14,
    PromoCaptureQueen    = 15,
}

/// <summary>
/// A chess move encoded as a 16-bit value: from-square (6 bits), to-square (6 bits),
/// flag (4 bits: quiet/castle/capture/en-passant/promotion).
/// </summary>
public readonly struct Move : IEquatable<Move>
{
    private readonly ushort _value;

    public Move(int from, int to, MoveFlag flag)
    {
        _value = (ushort)(((int)flag << 12) | ((from & 0x3F) << 6) | (to & 0x3F));
    }

    public int      To    =>             _value         & 0x3F;
    public int      From  =>            (_value >>  6)  & 0x3F;
    public MoveFlag Flag  => (MoveFlag)((_value >> 12)  & 0x0F);

    public bool IsCapture   => ((int)Flag & 0b0100) != 0;
    public bool IsPromotion => ((int)Flag & 0b1000) != 0;
    public bool IsEnPassant => Flag == MoveFlag.EnPassant;
    public bool IsCastle    => Flag == MoveFlag.KingsideCastle
                            || Flag == MoveFlag.QueensideCastle;

    /// 0=Knight, 1=Bishop, 2=Rook, 3=Queen. Only valid when IsPromotion.
    public int PromotionPieceIndex => (int)Flag & 0b0011;

    public string SquareName(int sq) =>
    $"{(char)('a' + (sq & 7))}{(char)('1' + (sq >> 3))}";

    /// <summary>
    /// Convert the move to UCI notation (e.g. "e2e4", "e7e8q").
    /// </summary>
    /// <returns>UCI move string.</returns>
    public string ToUci()
{
    var sb = new StringBuilder();
    sb.Append(SquareName(From));
    sb.Append(SquareName(To));

    if (IsPromotion)
    {
        char promo = PromotionPieceIndex switch
        {
            0 => 'n',
            1 => 'b',
            2 => 'r',
            _ => 'q',
        };
        sb.Append(promo);
    }

    return sb.ToString();
}

    /// <summary>
    /// Parse a UCI move string (e.g. "e2e4", "e7e8q") into a <see cref="Move"/>,
    /// validated against the position's legal moves.
    /// </summary>
    /// <param name="uci">UCI move string.</param>
    /// <param name="pos">Position to validate against.</param>
    /// <returns>The corresponding legal move.</param>
    /// <exception cref="FormatException">If the UCI string is invalid.</exception>
    public static Move FromUci(string uci, Position pos)
{
    if (uci.Length < 4)
        throw new FormatException($"Invalid UCI move: {uci}");

    int from = SquareIndex(uci[0], uci[1]);
    int to = SquareIndex(uci[2], uci[3]);

    MoveFlag flag = MoveFlag.Quiet;

    // Check if capture
    if (pos.Squares[to] != Piece.None)
        flag = MoveFlag.Capture;

    if (uci.Length >= 5)
    {
        char promo = uci[4];
        bool white = pos.WhiteToMove;
        int colorOffset = white ? 0 : 6;
        Piece promoPiece = promo switch
        {
            'n' => (Piece)(colorOffset + 1),
            'b' => (Piece)(colorOffset + 2),
            'r' => (Piece)(colorOffset + 3),
            'q' => (Piece)(colorOffset + 4),
            _ => throw new FormatException($"Invalid promotion piece: {promo}"),
        };

        flag = flag == MoveFlag.Capture
            ? (MoveFlag)(12 + (promoPiece - (Piece)(colorOffset + 1))) // PromoCaptureKnight..Queen
            : (MoveFlag)(8 + (promoPiece - (Piece)(colorOffset + 1))); // PromoteKnight..Queen
    }

    return new Move(from, to, flag);
}

    /// <summary>
    /// Try to parse a UCI move string into a <see cref="Move"/>, validated against
    /// the position's legal moves. Returns false if the string is invalid or illegal.
    /// </summary>
    /// <param name="uci">UCI move string.</param>
    /// <param name="pos">Position to validate against.</param>
    /// <param name="move">Output move on success.</param>
    /// <returns>True if the move was parsed and is legal.</returns>
    public static bool TryFromUci(string uci, Position pos, out Move move)
{
    move = default;

    if (uci.Length < 4)
        return false;

    int from;
    int to;
    try
    {
        from = SquareIndex(uci[0], uci[1]);
        to = SquareIndex(uci[2], uci[3]);
    }
    catch (FormatException)
    {
        return false;
    }

    Span<Move> legal = stackalloc Move[256];
    int n = LegalMoveGenerator.Generate(pos, legal);

    for (int i = 0; i < n; i++)
    {
        if (legal[i].From != from || legal[i].To != to)
            continue;

        if (uci.Length >= 5)
        {
            if (!legal[i].IsPromotion)
                continue;
            if (legal[i].PromotionPieceIndex != PromotionPieceIndexOf(uci[4], pos.WhiteToMove))
                continue;
        }

        move = legal[i];
        return true;
    }

    return false;
}

private static int PromotionPieceIndexOf(char promo, bool white)
{
    int colorOffset = white ? 0 : 6;
    Piece promoPiece = promo switch
    {
        'n' => (Piece)(colorOffset + 1),
        'b' => (Piece)(colorOffset + 2),
        'r' => (Piece)(colorOffset + 3),
        'q' => (Piece)(colorOffset + 4),
        _ => Piece.None,
    };
    return promoPiece == Piece.None ? -1 : (int)promoPiece - colorOffset - 1;
}

private static int SquareIndex(char fileChar, char rankChar)
{
    int file = fileChar - 'a';
    int rank = rankChar - '1';
    if (file < 0 || file > 7 || rank < 0 || rank > 7)
        throw new FormatException($"Invalid square: {fileChar}{rankChar}");
    return rank * 8 + file;
}

public bool Equals(Move other) => _value == other._value;
    public override bool Equals(object? o) => o is Move m && Equals(m);
    public override int GetHashCode() => _value;
    public static bool operator ==(Move a, Move b) => a._value == b._value;
    public static bool operator !=(Move a, Move b) => a._value != b._value;
}
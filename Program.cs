internal class Program
{
    static void Main()
    {
        int Sq(string s) => (s[1] - '1') * 8 + (s[0] - 'a');

        Move pawnPush = new(Sq("e2"), Sq("e4"), MoveFlag.DoublePawnPush);
        Move castle   = new(Sq("e1"), Sq("g1"), MoveFlag.KingsideCastle);
        Move promo    = new(Sq("e7"), Sq("e8"), MoveFlag.PromoteQueen);
        Move ep       = new(Sq("e5"), Sq("d6"), MoveFlag.EnPassant);

        foreach (var m in new[] { pawnPush, castle, promo, ep })
        {
            System.Console.WriteLine(
                $"{m.ToUci(),-5}  flag={m.Flag,-15} "
              + $"capture={m.IsCapture} promo={m.IsPromotion} "
              + $"castle={m.IsCastle} ep={m.IsEnPassant}");
        }

        // Round-trip sanity: pack and unpack
        Move m2 = new(Sq("a1"), Sq("h8"), MoveFlag.Capture);
        System.Diagnostics.Debug.Assert(m2.From == Sq("a1"));
        System.Diagnostics.Debug.Assert(m2.To   == Sq("h8"));
        System.Diagnostics.Debug.Assert(m2.IsCapture);
    }
}
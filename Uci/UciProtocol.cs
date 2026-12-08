using System.Text;

public static class UciProtocol
{
    public const string Uci = "uci";
    public const string IsReady = "isready";
    public const string UciNewGame = "ucinewgame";
    public const string Quit = "quit";
    public const string Stop = "stop";

    public static string Position(string fen, IEnumerable<string>? moves = null)
    {
        var sb = new StringBuilder();
        sb.Append("position fen ").Append(fen);
        if (moves != null)
        {
            sb.Append(" moves");
            foreach (string m in moves)
                sb.Append(' ').Append(m);
        }
        return sb.ToString();
    }

    public static string Go(int? wtime = null, int? btime = null, int? winc = null, int? binc = null,
        int? movestogo = null, int? depth = null, int? nodes = null, int? movetime = null)
    {
        var sb = new StringBuilder("go");
        AppendNullable(sb, "wtime", wtime);
        AppendNullable(sb, "btime", btime);
        AppendNullable(sb, "winc", winc);
        AppendNullable(sb, "binc", binc);
        AppendNullable(sb, "movestogo", movestogo);
        AppendNullable(sb, "depth", depth);
        AppendNullable(sb, "nodes", nodes);
        AppendNullable(sb, "movetime", movetime);
        return sb.ToString();
    }

    private static void AppendNullable(StringBuilder sb, string name, int? value)
    {
        if (value.HasValue)
            sb.Append(' ').Append(name).Append(' ').Append(value.Value);
    }

    public sealed class Info
    {
        public int? Depth;
        public int? SelDepth;
        public int? Time;
        public int? Nodes;
        public ulong? Hashfull;
        public int? Nps;
        public int? ScoreCp;
        public int? ScoreMate;
        public string? Pv;
        public string? CurrMove;
        public int? CurrMoveNumber;
        public string? MultiPv;
    }

    public static bool TryParseInfo(string line, out Info info)
    {
        info = new Info();

        if (!line.StartsWith("info "))
            return false;

        string[] parts = line.AsSpan(5).ToString().Split(' ');
        for (int i = 0; i < parts.Length; i++)
        {
            switch (parts[i])
            {
                case "depth":
                    info.Depth = ParseInt(parts, ref i);
                    break;
                case "seldepth":
                    info.SelDepth = ParseInt(parts, ref i);
                    break;
                case "time":
                    info.Time = ParseInt(parts, ref i);
                    break;
                case "nodes":
                    info.Nodes = ParseInt(parts, ref i);
                    break;
                case "hashfull":
                    info.Hashfull = ParseULong(parts, ref i);
                    break;
                case "nps":
                    info.Nps = ParseInt(parts, ref i);
                    break;
                case "score":
                    if (i + 1 < parts.Length)
                    {
                        if (parts[i + 1] == "cp" && i + 2 < parts.Length)
                        {
                            info.ScoreCp = ParseInt(parts, ref i);
                            i++; // skip cp
                        }
                        else if (parts[i + 1] == "mate" && i + 2 < parts.Length)
                        {
                            info.ScoreMate = ParseInt(parts, ref i);
                            i++; // skip mate
                        }
                    }
                    break;
                case "pv":
                    var pv = new StringBuilder();
                    i++;
                    while (i < parts.Length && !IsInfoToken(parts[i]))
                    {
                        pv.Append(parts[i]).Append(' ');
                        i++;
                    }
                    i--; // for-loop will increment
                    info.Pv = pv.ToString().Trim();
                    break;
                case "currmove":
                    info.CurrMove = ParseNext(parts, ref i);
                    break;
                case "currmovenumber":
                    info.CurrMoveNumber = ParseInt(parts, ref i);
                    break;
            }
        }

        return true;
    }

    private static bool IsInfoToken(string token)
    {
        return token == "depth" || token == "seldepth" || token == "time" || token == "nodes"
            || token == "hashfull" || token == "nps" || token == "score" || token == "pv"
            || token == "currmove" || token == "currmovenumber" || token == "multipv"
            || token == "tbhits" || token == "sbhits";
    }

    private static int ParseInt(string[] parts, ref int i)
    {
        i++;
        if (i < parts.Length && int.TryParse(parts[i], out int v))
            return v;
        return 0;
    }

    private static ulong ParseULong(string[] parts, ref int i)
    {
        i++;
        if (i < parts.Length && ulong.TryParse(parts[i], out ulong v))
            return v;
        return 0;
    }

    private static string? ParseNext(string[] parts, ref int i)
    {
        i++;
        if (i < parts.Length)
            return parts[i];
        return null;
    }
}

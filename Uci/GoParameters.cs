using System.Diagnostics.CodeAnalysis;

/// <summary>
/// Parsed parameters from a UCI <c>go</c> command.
/// </summary>
public sealed class GoParameters
{
    public int? Depth;
    public int? MovetimeMs;
    public int? WtimeMs;
    public int? BtimeMs;
    public int? WincMs;
    public int? BincMs;
    public int? Movestogo;
    public long? Nodes;
    public int? Mate;
    public bool Infinite;

    /// <summary>
    /// Parse a UCI <c>go</c> command string into parameters.
    /// </summary>
    /// <param name="args">The <c>go</c> command arguments (everything after "go ").</param>
    /// <param name="parameters">Output parameters on success.</param>
    /// <returns>True if parsing succeeded.</returns>
    public static bool TryParse(string args, [NotNullWhen(true)] out GoParameters? parameters)
    {
        parameters = new GoParameters();

        var parts = args.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            switch (parts[i])
            {
                case "depth":
                    if (i + 1 < parts.Length && int.TryParse(parts[++i], out int depthValue))
                        parameters.Depth = depthValue;
                    break;
                case "movetime":
                    if (i + 1 < parts.Length && int.TryParse(parts[++i], out int movetimeValue))
                        parameters.MovetimeMs = movetimeValue;
                    break;
                case "wtime":
                    if (i + 1 < parts.Length && int.TryParse(parts[++i], out int wtimeValue))
                        parameters.WtimeMs = wtimeValue;
                    break;
                case "btime":
                    if (i + 1 < parts.Length && int.TryParse(parts[++i], out int btimeValue))
                        parameters.BtimeMs = btimeValue;
                    break;
                case "winc":
                    if (i + 1 < parts.Length && int.TryParse(parts[++i], out int wincValue))
                        parameters.WincMs = wincValue;
                    break;
                case "binc":
                    if (i + 1 < parts.Length && int.TryParse(parts[++i], out int bincValue))
                        parameters.BincMs = bincValue;
                    break;
                case "movestogo":
                    if (i + 1 < parts.Length && int.TryParse(parts[++i], out int movestogoValue))
                        parameters.Movestogo = movestogoValue;
                    break;
                case "nodes":
                    if (i + 1 < parts.Length && long.TryParse(parts[++i], out long nodesValue))
                        parameters.Nodes = nodesValue;
                    break;
                case "mate":
                    if (i + 1 < parts.Length && int.TryParse(parts[++i], out int mateValue))
                        parameters.Mate = mateValue;
                    break;
                case "infinite":
                    parameters.Infinite = true;
                    break;
                case "ponder":
                    // Pondering is not implemented; the search still runs so the
                    // GUI can read a bestmove after switching to normal search.
                    break;
            }
        }

        return true;
    }
}

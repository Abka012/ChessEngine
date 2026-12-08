namespace ChessEngine.Lichess;

public sealed class Challenge
{
    public string Id { get; set; } = "";
    public string Status { get; set; } = "";
    public Challenger Challenger { get; set; } = new();
    public DestinedUser DestinedUser { get; set; } = new();
    public Variant Variant { get; set; } = new();
    public TimeControl TimeControl { get; set; } = new();
    public string Color { get; set; } = "";
}

public sealed class Challenger
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public int Rating { get; set; }
}

public sealed class DestinedUser
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class Variant
{
    public string Key { get; set; } = "standard";
    public string Name { get; set; } = "Standard";
    public bool Standard { get; set; } = true;
}

public sealed class TimeControl
{
    public string Type { get; set; } = "";
    public int Seconds { get; set; }
    public int Increment { get; set; }
}

public sealed class GameEvent
{
    public string Type { get; set; } = "";
    public string Id { get; set; } = "";
    public string Status { get; set; } = "";
    public string Winner { get; set; } = "";
    public string State { get; set; } = "";
    public string Move { get; set; } = "";
}

public sealed class Account
{
    public string Id { get; set; } = "";
    public string Username { get; set; } = "";
    public string Title { get; set; } = "";
}

namespace LobbyService.Models;

public class Lobby
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public string Game { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string MinRank { get; set; } = string.Empty;
    public int SlotsTotal { get; set; }
    public string Status { get; set; } = "open";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Application
{
    public int Id { get; set; }
    public int LobbyId { get; set; }
    public int PlayerId { get; set; }
    public string Message { get; set; } = string.Empty;
    public string Status { get; set; } = "pending";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class LobbyRequest
{
    public int OwnerId { get; set; }
    public string? Game { get; set; }
    public string? Mode { get; set; }
    public string? Region { get; set; }
    public string? MinRank { get; set; }
    public int SlotsTotal { get; set; }

    public string? Validate()
    {
        if (OwnerId <= 0)
            return "ownerId is required";

        if (string.IsNullOrWhiteSpace(Game))
            return "game is required";

        if (SlotsTotal < 2 || SlotsTotal > 10)
            return "slotsTotal must be between 2 and 10";

        return null;
    }
}

public class ApplicationRequest
{
    public int PlayerId { get; set; }
    public string? Message { get; set; }

    public string? Validate()
    {
        if (PlayerId <= 0)
            return "playerId is required";

        return null;
    }
}

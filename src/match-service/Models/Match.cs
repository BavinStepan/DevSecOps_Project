namespace MatchService.Models;

public class Match
{
    public int Id { get; set; }
    public int LobbyId { get; set; }
    public string Game { get; set; } = string.Empty;
    public string Score { get; set; } = string.Empty;
    public string WinnerTeam { get; set; } = string.Empty;
    public DateTimeOffset PlayedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<Participant> Participants { get; set; } = new();
}

public class Participant
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public int PlayerId { get; set; }
    public string Team { get; set; } = string.Empty;
}

public class MatchRequest
{
    public int LobbyId { get; set; }
    public string? Game { get; set; }
    public string? Score { get; set; }
    public string? WinnerTeam { get; set; }
    public List<ParticipantRequest>? Participants { get; set; }

    public string? Validate()
    {
        if (LobbyId <= 0)
            return "lobbyId is required";

        if (string.IsNullOrWhiteSpace(Game))
            return "game is required";

        if (Participants is null || Participants.Count == 0)
            return "participants are required";

        if (WinnerTeam is not null && WinnerTeam != "a" && WinnerTeam != "b")
            return "winnerTeam must be 'a' or 'b'";

        if (Participants.Any(p => p.PlayerId <= 0))
            return "playerId must be positive";

        if (Participants.Any(p => p.Team != "a" && p.Team != "b"))
            return "team must be 'a' or 'b'";

        return null;
    }
}

public class ParticipantRequest
{
    public int PlayerId { get; set; }
    public string Team { get; set; } = string.Empty;
}

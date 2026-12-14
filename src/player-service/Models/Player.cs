namespace PlayerService.Models;

public class Player
{
    public int Id { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public string Game { get; set; } = string.Empty;
    public string Rank { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class PlayerRequest
{
    public string? Nickname { get; set; }
    public string? Game { get; set; }
    public string? Rank { get; set; }
    public string? Region { get; set; }

    // Валидация руками, чтобы отвечать своим текстом, а не дефолтным ProblemDetails
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Nickname))
            return "nickname is required";

        if (Nickname.Length > 32)
            return "nickname is too long (max 32)";

        if (string.IsNullOrWhiteSpace(Game))
            return "game is required";

        if (Rank?.Length > 32 || Region?.Length > 16)
            return "rank or region is too long";

        return null;
    }
}

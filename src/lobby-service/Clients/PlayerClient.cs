using System.Net;

namespace LobbyService.Clients;

public class PlayerClient(HttpClient http, ILogger<PlayerClient> logger)
{
    // Спрашиваем у player-service, существует ли игрок. Это межсервисный вызов по HTTP.
    public async Task<PlayerLookup> ExistsAsync(int playerId, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.GetAsync($"/players/{playerId}", ct);

            if (response.StatusCode == HttpStatusCode.OK)
                return PlayerLookup.Found;

            if (response.StatusCode == HttpStatusCode.NotFound)
                return PlayerLookup.NotFound;

            logger.LogWarning("player-service answered {Code} for player {Id}", (int)response.StatusCode, playerId);
            return PlayerLookup.Unavailable;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "player-service is unavailable, player {Id} is not checked", playerId);
            return PlayerLookup.Unavailable;
        }
    }
}

public enum PlayerLookup
{
    Found,
    NotFound,
    Unavailable
}

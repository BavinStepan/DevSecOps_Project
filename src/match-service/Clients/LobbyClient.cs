using System.Net;

namespace MatchService.Clients;

public class LobbyClient(HttpClient http, ILogger<LobbyClient> logger)
{
    // Проверяем у lobby-service, что матч записывается по существующему лобби
    public async Task<LobbyLookup> ExistsAsync(int lobbyId, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.GetAsync($"/lobbies/{lobbyId}", ct);

            if (response.StatusCode == HttpStatusCode.OK)
                return LobbyLookup.Found;

            if (response.StatusCode == HttpStatusCode.NotFound)
                return LobbyLookup.NotFound;

            logger.LogWarning("lobby-service answered {Code} for lobby {Id}", (int)response.StatusCode, lobbyId);
            return LobbyLookup.Unavailable;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "lobby-service is unavailable, lobby {Id} is not checked", lobbyId);
            return LobbyLookup.Unavailable;
        }
    }
}

public enum LobbyLookup
{
    Found,
    NotFound,
    Unavailable
}

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using LobbyService.Cache;
using LobbyService.Clients;
using LobbyService.Data;
using LobbyService.Models;

namespace LobbyService.Endpoints;

public static class LobbyEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapLobbyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/lobbies");

        // Список лобби. Если фильтров нет, отдаём открытые и кешируем: это самый частый запрос
        group.MapGet("/", async (string? game, string? status, AppDbContext db, LobbyCache cache, CancellationToken ct) =>
        {
            var useCache = string.IsNullOrEmpty(status);

            if (useCache)
            {
                var cached = await cache.GetAsync(game ?? "all");
                if (cached is not null)
                    return Results.Content(cached, "application/json");
            }

            var query = db.Lobbies.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(game))
                query = query.Where(l => l.Game == game);

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(l => l.Status == status);
            else
                query = query.Where(l => l.Status == "open");

            var lobbies = await query.OrderBy(l => l.Id).ToListAsync(ct);
            var json = JsonSerializer.Serialize(lobbies, Json);

            if (useCache)
                await cache.SetAsync(game ?? "all", json);

            return Results.Content(json, "application/json");
        });

        group.MapGet("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var lobby = await db.Lobbies.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, ct);
            return lobby is null ? NotFound(id) : Results.Ok(lobby);
        });

        group.MapPost("/", async (LobbyRequest request, AppDbContext db, PlayerClient players, LobbyCache cache, CancellationToken ct) =>
        {
            var error = request.Validate();
            if (error is not null)
                return Results.BadRequest(new { error, code = 400 });

            var owner = await players.ExistsAsync(request.OwnerId, ct);
            if (owner == PlayerLookup.NotFound)
                return Results.BadRequest(new { error = "owner does not exist in player-service", code = 400 });

            if (owner == PlayerLookup.Unavailable)
                return Results.Json(new { error = "player-service is unavailable, cannot check owner", code = 503 }, statusCode: 503);

            var lobby = new Lobby
            {
                OwnerId = request.OwnerId,
                Game = request.Game!.Trim(),
                Mode = request.Mode?.Trim() ?? string.Empty,
                Region = request.Region?.Trim() ?? string.Empty,
                MinRank = request.MinRank?.Trim() ?? string.Empty,
                SlotsTotal = request.SlotsTotal
            };

            db.Lobbies.Add(lobby);
            await db.SaveChangesAsync(ct);
            await cache.InvalidateAsync();

            return Results.Created($"/lobbies/{lobby.Id}", lobby);
        });

        group.MapPut("/{id:int}", async (int id, LobbyRequest request, AppDbContext db, LobbyCache cache, CancellationToken ct) =>
        {
            var error = request.Validate();
            if (error is not null)
                return Results.BadRequest(new { error, code = 400 });

            var lobby = await db.Lobbies.FirstOrDefaultAsync(l => l.Id == id, ct);
            if (lobby is null)
                return NotFound(id);

            lobby.Game = request.Game!.Trim();
            lobby.Mode = request.Mode?.Trim() ?? string.Empty;
            lobby.Region = request.Region?.Trim() ?? string.Empty;
            lobby.MinRank = request.MinRank?.Trim() ?? string.Empty;
            lobby.SlotsTotal = request.SlotsTotal;

            await db.SaveChangesAsync(ct);
            await cache.InvalidateAsync();

            return Results.Ok(lobby);
        });

        group.MapDelete("/{id:int}", async (int id, AppDbContext db, LobbyCache cache, CancellationToken ct) =>
        {
            var lobby = await db.Lobbies.FirstOrDefaultAsync(l => l.Id == id, ct);
            if (lobby is null)
                return NotFound(id);

            db.Lobbies.Remove(lobby);
            await db.SaveChangesAsync(ct);
            await cache.InvalidateAsync();

            return Results.NoContent();
        });

        group.MapGet("/{id:int}/applications", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var lobbyExists = await db.Lobbies.AnyAsync(l => l.Id == id, ct);
            if (!lobbyExists)
                return NotFound(id);

            var applications = await db.Applications.AsNoTracking()
                .Where(a => a.LobbyId == id)
                .OrderBy(a => a.Id)
                .ToListAsync(ct);

            return Results.Ok(applications);
        });

        group.MapPost("/{id:int}/applications", async (int id, ApplicationRequest request, AppDbContext db, PlayerClient players, CancellationToken ct) =>
        {
            var error = request.Validate();
            if (error is not null)
                return Results.BadRequest(new { error, code = 400 });

            var lobby = await db.Lobbies.FirstOrDefaultAsync(l => l.Id == id, ct);
            if (lobby is null)
                return NotFound(id);

            if (lobby.Status != "open")
                return Results.Conflict(new { error = "lobby is not open for new applications", code = 409 });

            var applicant = await players.ExistsAsync(request.PlayerId, ct);
            if (applicant == PlayerLookup.NotFound)
                return Results.BadRequest(new { error = "player does not exist in player-service", code = 400 });

            if (applicant == PlayerLookup.Unavailable)
                return Results.Json(new { error = "player-service is unavailable, cannot check player", code = 503 }, statusCode: 503);

            var application = new Application
            {
                LobbyId = id,
                PlayerId = request.PlayerId,
                Message = request.Message?.Trim() ?? string.Empty
            };

            db.Applications.Add(application);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Results.Conflict(new { error = "player already applied to this lobby", code = 409 });
            }

            return Results.Created($"/lobbies/{id}/applications/{application.Id}", application);
        });

        group.MapPost("/{id:int}/applications/{applicationId:int}/accept", async (int id, int applicationId, AppDbContext db, LobbyCache cache, CancellationToken ct) =>
        {
            var lobby = await db.Lobbies.FirstOrDefaultAsync(l => l.Id == id, ct);
            if (lobby is null)
                return NotFound(id);

            var application = await db.Applications.FirstOrDefaultAsync(a => a.Id == applicationId && a.LobbyId == id, ct);
            if (application is null)
                return Results.NotFound(new { error = "application not found", id = applicationId, code = 404 });

            if (application.Status == "accepted")
                return Results.Conflict(new { error = "application is already accepted", code = 409 });

            var accepted = await db.Applications.CountAsync(a => a.LobbyId == id && a.Status == "accepted", ct);
            if (accepted >= lobby.SlotsTotal)
                return Results.Conflict(new { error = "lobby is already full", code = 409 });

            application.Status = "accepted";

            if (accepted + 1 >= lobby.SlotsTotal)
                lobby.Status = "full";

            await db.SaveChangesAsync(ct);
            await cache.InvalidateAsync();

            return Results.Ok(new { lobby.Status, application });
        });

        group.MapDelete("/{id:int}/applications/{applicationId:int}", async (int id, int applicationId, AppDbContext db, CancellationToken ct) =>
        {
            var application = await db.Applications.FirstOrDefaultAsync(a => a.Id == applicationId && a.LobbyId == id, ct);
            if (application is null)
                return Results.NotFound(new { error = "application not found", id = applicationId, code = 404 });

            db.Applications.Remove(application);
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });

        return app;
    }

    private static IResult NotFound(int id) =>
        Results.NotFound(new { error = "lobby not found", id, code = 404 });
}

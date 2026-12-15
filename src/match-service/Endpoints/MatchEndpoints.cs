using Microsoft.EntityFrameworkCore;
using MatchService.Clients;
using MatchService.Data;
using MatchService.Models;

namespace MatchService.Endpoints;

public static class MatchEndpoints
{
    public static IEndpointRouteBuilder MapMatchEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/matches");

        group.MapGet("/", async (string? game, int? playerId, AppDbContext db, CancellationToken ct) =>
        {
            var query = db.Matches.AsNoTracking().Include(m => m.Participants).AsQueryable();

            if (!string.IsNullOrWhiteSpace(game))
                query = query.Where(m => m.Game == game);

            if (playerId is > 0)
                query = query.Where(m => m.Participants.Any(p => p.PlayerId == playerId));

            var matches = await query.OrderBy(m => m.Id).ToListAsync(ct);
            return Results.Ok(matches);
        });

        group.MapGet("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var match = await db.Matches.AsNoTracking().Include(m => m.Participants)
                .FirstOrDefaultAsync(m => m.Id == id, ct);

            return match is null ? NotFound(id) : Results.Ok(match);
        });

        group.MapPost("/", async (MatchRequest request, AppDbContext db, LobbyClient lobbies, CancellationToken ct) =>
        {
            var error = request.Validate();
            if (error is not null)
                return Results.BadRequest(new { error, code = 400 });

            var lobby = await lobbies.ExistsAsync(request.LobbyId, ct);
            if (lobby == LobbyLookup.NotFound)
                return Results.BadRequest(new { error = "lobby does not exist in lobby-service", code = 400 });

            if (lobby == LobbyLookup.Unavailable)
                return Results.Json(new { error = "lobby-service is unavailable, cannot check lobby", code = 503 }, statusCode: 503);

            var match = new Match
            {
                LobbyId = request.LobbyId,
                Game = request.Game!.Trim(),
                Score = request.Score?.Trim() ?? string.Empty,
                WinnerTeam = request.WinnerTeam ?? string.Empty,
                Participants = request.Participants!
                    .Select(p => new Participant { PlayerId = p.PlayerId, Team = p.Team })
                    .ToList()
            };

            db.Matches.Add(match);
            await db.SaveChangesAsync(ct);

            return Results.Created($"/matches/{match.Id}", match);
        });

        group.MapDelete("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var match = await db.Matches.FirstOrDefaultAsync(m => m.Id == id, ct);
            if (match is null)
                return NotFound(id);

            db.Matches.Remove(match);
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });

        return app;
    }

    private static IResult NotFound(int id) =>
        Results.NotFound(new { error = "match not found", id, code = 404 });
}

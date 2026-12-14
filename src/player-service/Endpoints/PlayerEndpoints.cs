using Microsoft.EntityFrameworkCore;
using PlayerService.Data;
using PlayerService.Models;

namespace PlayerService.Endpoints;

public static class PlayerEndpoints
{
    public static IEndpointRouteBuilder MapPlayerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/players");

        group.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Players.AsNoTracking().OrderBy(p => p.Id).ToListAsync(ct)));

        group.MapGet("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
            return player is null ? NotFound(id) : Results.Ok(player);
        });

        group.MapPost("/", async (PlayerRequest request, AppDbContext db, CancellationToken ct) =>
        {
            var error = request.Validate();
            if (error is not null)
                return Results.BadRequest(new { error, code = 400 });

            var player = new Player
            {
                Nickname = request.Nickname!.Trim(),
                Game = request.Game!.Trim(),
                Rank = request.Rank?.Trim() ?? string.Empty,
                Region = request.Region?.Trim() ?? string.Empty
            };

            db.Players.Add(player);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Conflict();
            }

            return Results.Created($"/players/{player.Id}", player);
        });

        group.MapPut("/{id:int}", async (int id, PlayerRequest request, AppDbContext db, CancellationToken ct) =>
        {
            var error = request.Validate();
            if (error is not null)
                return Results.BadRequest(new { error, code = 400 });

            var player = await db.Players.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (player is null)
                return NotFound(id);

            player.Nickname = request.Nickname!.Trim();
            player.Game = request.Game!.Trim();
            player.Rank = request.Rank?.Trim() ?? string.Empty;
            player.Region = request.Region?.Trim() ?? string.Empty;

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Conflict();
            }

            return Results.Ok(player);
        });

        group.MapDelete("/{id:int}", async (int id, AppDbContext db, CancellationToken ct) =>
        {
            var player = await db.Players.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (player is null)
                return NotFound(id);

            db.Players.Remove(player);
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });

        return app;
    }

    private static IResult NotFound(int id) =>
        Results.NotFound(new { error = "player not found", id, code = 404 });

    private static IResult Conflict() =>
        Results.Conflict(new { error = "player with this nickname already exists in this game", code = 409 });
}

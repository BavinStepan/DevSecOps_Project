using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Пока данные в памяти: база появится на этапе Docker Compose.
var players = new ConcurrentDictionary<int, Player>();
var nextId = 0;

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "player-service",
    time = DateTimeOffset.UtcNow
}));

app.MapGet("/players", () => Results.Ok(players.Values.OrderBy(p => p.Id)));

app.MapGet("/players/{id:int}", (int id) =>
    players.TryGetValue(id, out var player)
        ? Results.Ok(player)
        : Results.NotFound(new { error = "player not found", code = 404 }));

app.MapPost("/players", (PlayerRequest request) =>
{
    if (string.IsNullOrWhiteSpace(request.Nickname))
        return Results.BadRequest(new { error = "nickname is required", code = 400 });

    var id = Interlocked.Increment(ref nextId);
    var player = new Player(id, request.Nickname, request.Game, request.Rank, request.Region);
    players[id] = player;

    return Results.Created($"/players/{id}", player);
});

app.MapDelete("/players/{id:int}", (int id) =>
    players.TryRemove(id, out _)
        ? Results.NoContent()
        : Results.NotFound(new { error = "player not found", code = 404 }));

app.Run();

record Player(int Id, string Nickname, string Game, string Rank, string Region);

record PlayerRequest(string Nickname, string Game, string Rank, string Region);

using Microsoft.EntityFrameworkCore;
using MatchService.Clients;
using MatchService.Data;
using MatchService.Endpoints;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=app;Username=postgres;Password=1234";

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

var lobbyServiceUrl = builder.Configuration["LobbyService:BaseUrl"] ?? "http://localhost:8082";
builder.Services.AddHttpClient<LobbyClient>(client =>
{
    client.BaseAddress = new Uri(lobbyServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(3);
});

var app = builder.Build();

await DbInitializer.MigrateDatabaseAsync(app.Services, app.Logger);

app.MapGet("/", () => Results.Ok(new
{
    service = "match-service",
    version = "1.0",
    endpoints = new[]
    {
        "GET /health",
        "GET /matches?game=&playerId=",
        "GET /matches/{id}",
        "POST /matches",
        "DELETE /matches/{id}"
    }
}));

app.MapGet("/health", async (AppDbContext db, LobbyClient lobbies, CancellationToken ct) =>
{
    var database = "down";
    try
    {
        database = await db.Database.CanConnectAsync(ct) ? "up" : "down";
    }
    catch
    {
        database = "down";
    }

    var lobbyService = (await lobbies.ExistsAsync(1, ct)) == LobbyLookup.Unavailable ? "down" : "up";
    var ok = database == "up" && lobbyService == "up";

    return Results.Json(new
    {
        status = ok ? "ok" : "degraded",
        service = "match-service",
        database,
        lobbyService,
        time = DateTimeOffset.UtcNow
    }, statusCode: ok ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
});

app.MapMatchEndpoints();

app.Run();

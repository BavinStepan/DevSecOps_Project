using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using LobbyService.Cache;
using LobbyService.Clients;
using LobbyService.Data;
using LobbyService.Endpoints;

var builder = WebApplication.CreateBuilder(args);

// Строка подключения приходит из compose через ConnectionStrings__Default
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=app;Username=postgres;Password=1234";

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

// Адрес player-service тоже приходит из окружения: PlayerService__BaseUrl
var playerServiceUrl = builder.Configuration["PlayerService:BaseUrl"] ?? "http://localhost:8080";
builder.Services.AddHttpClient<PlayerClient>(client =>
{
    client.BaseAddress = new Uri(playerServiceUrl);
    client.Timeout = TimeSpan.FromSeconds(3);
});

// Redis: если его нет, сервис продолжает работать без кеша
var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var options = ConfigurationOptions.Parse(redisConnection);
    options.AbortOnConnectFail = false;
    options.ConnectTimeout = 2000;
    return ConnectionMultiplexer.Connect(options);
});
builder.Services.AddSingleton<LobbyCache>();

var app = builder.Build();

await DbInitializer.MigrateDatabaseAsync(app.Services, app.Logger);

app.MapGet("/", () => Results.Ok(new
{
    service = "lobby-service",
    version = "1.0",
    endpoints = new[]
    {
        "GET /health",
        "GET /lobbies?game=&status=",
        "GET /lobbies/{id}",
        "POST /lobbies",
        "PUT /lobbies/{id}",
        "DELETE /lobbies/{id}",
        "GET /lobbies/{id}/applications",
        "POST /lobbies/{id}/applications",
        "POST /lobbies/{id}/applications/{applicationId}/accept",
        "DELETE /lobbies/{id}/applications/{applicationId}"
    }
}));

// Healthcheck проверяет базу, кеш и соседа: если что-то недоступно, видно что именно
app.MapGet("/health", async (AppDbContext db, IConnectionMultiplexer redis, PlayerClient players, CancellationToken ct) =>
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

    var cache = "down";
    try
    {
        cache = redis.IsConnected ? "up" : "down";
    }
    catch
    {
        cache = "down";
    }

    var playerService = (await players.ExistsAsync(1, ct)) == PlayerLookup.Unavailable ? "down" : "up";

    var ok = database == "up" && playerService == "up";

    return Results.Json(new
    {
        status = ok ? "ok" : "degraded",
        service = "lobby-service",
        database,
        cache,
        playerService,
        time = DateTimeOffset.UtcNow
    }, statusCode: ok ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
});

app.MapLobbyEndpoints();

app.Run();

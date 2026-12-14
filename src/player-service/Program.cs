using Microsoft.EntityFrameworkCore;
using PlayerService.Data;
using PlayerService.Endpoints;

var builder = WebApplication.CreateBuilder(args);

// Строка подключения приходит из переменной окружения ConnectionStrings__Default (compose),
// локальный фолбэк нужен только для запуска вне контейнера
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=app;Username=postgres;Password=1234";

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

var app = builder.Build();

// Схему создаём на старте: база в compose поднимается параллельно с сервисом
await DbInitializer.MigrateDatabaseAsync(app.Services, app.Logger);

app.MapGet("/", () => Results.Ok(new
{
    service = "player-service",
    version = "1.0",
    endpoints = new[] { "GET /health", "GET /players", "GET /players/{id}", "POST /players", "PUT /players/{id}", "DELETE /players/{id}" }
}));

// Healthcheck проверяет и сам сервис, и доступность базы: если база упала, отдаём 503
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
{
    var dbOk = await db.Database.CanConnectAsync(ct);

    return Results.Json(new
    {
        status = dbOk ? "ok" : "degraded",
        service = "player-service",
        database = dbOk ? "up" : "down",
        time = DateTimeOffset.UtcNow
    }, statusCode: dbOk ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
});

app.MapPlayerEndpoints();

app.Run();

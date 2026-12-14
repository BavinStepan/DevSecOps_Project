using Microsoft.EntityFrameworkCore;

namespace LobbyService.Data;

public static class DbInitializer
{
    // Ждём базу и накатываем свои миграции. Схема lobby принадлежит только этому сервису.
    public static async Task MigrateDatabaseAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        const int attempts = 15;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                await db.Database.MigrateAsync(ct);
                logger.LogInformation("database migrations applied (attempt {Attempt})", attempt);
                return;
            }
            catch (Exception ex) when (attempt < attempts)
            {
                logger.LogWarning("database is not ready yet (attempt {Attempt}/{Attempts}): {Message}", attempt, attempts, ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }

        throw new InvalidOperationException("database is not available, giving up");
    }
}

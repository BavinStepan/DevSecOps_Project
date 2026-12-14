using Microsoft.EntityFrameworkCore;

namespace PlayerService.Data;

public static class DbInitializer
{
    // База в compose может подняться позже сервиса, поэтому схему создаём с повторами.
    // В учебном проекте EnsureCreated достаточно; в реальном - EF-миграции и отдельный шаг деплоя.
    public static async Task EnsureDatabaseAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        const int attempts = 15;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                await db.Database.EnsureCreatedAsync(ct);
                logger.LogInformation("database is ready (attempt {Attempt})", attempt);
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

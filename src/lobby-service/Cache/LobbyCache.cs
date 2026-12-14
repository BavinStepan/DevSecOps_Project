using StackExchange.Redis;

namespace LobbyService.Cache;

public class LobbyCache(IConnectionMultiplexer redis, ILogger<LobbyCache> logger)
{
    private const string VersionKey = "lobbies:version";
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(20);

    // Кеш необязателен: если Redis лежит, сервис работает через базу, просто медленнее
    public async Task<string?> GetAsync(string suffix)
    {
        try
        {
            var db = redis.GetDatabase();
            var version = await db.StringGetAsync(VersionKey);
            var key = $"lobbies:v{version}:{suffix}";
            var value = await db.StringGetAsync(key);

            return value.HasValue ? value.ToString() : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning("redis is unavailable for read: {Message}", ex.Message);
            return null;
        }
    }

    public async Task SetAsync(string suffix, string json)
    {
        try
        {
            var db = redis.GetDatabase();
            var version = await db.StringGetAsync(VersionKey);
            var key = $"lobbies:v{version}:{suffix}";

            await db.StringSetAsync(key, json, Ttl);
        }
        catch (Exception ex)
        {
            logger.LogWarning("redis is unavailable for write: {Message}", ex.Message);
        }
    }

    // После любого изменения списка старые ключи становятся неактуальными
    public async Task InvalidateAsync()
    {
        try
        {
            await redis.GetDatabase().StringIncrementAsync(VersionKey);
        }
        catch (Exception ex)
        {
            logger.LogWarning("redis is unavailable for invalidation: {Message}", ex.Message);
        }
    }
}

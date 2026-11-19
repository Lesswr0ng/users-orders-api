using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Distributed;

namespace UsersOrders.Api.Caching;

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken ct);
    Task SetAsync<T>(string key, T value, CancellationToken ct);
    Task RemoveAsync(string key, CancellationToken ct);
}

public static class CacheKeys
{
    public static string User(string id) => $"user:{id}";
    public static string Order(string id) => $"order:{id}";
}

// Redis via IDistributedCache. If Redis is down the API keeps working (straight to Mongo),
// errors are only logged. (A circuit breaker here is one of the bonus points.)
public class RedisCacheService(IDistributedCache cache, IConfiguration config, ILogger<RedisCacheService> logger)
    : ICacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly TimeSpan _ttl = TimeSpan.FromSeconds(config.GetValue("Cache:TtlSeconds", 60));

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct)
    {
        try
        {
            var json = await cache.GetStringAsync(key, ct);
            if (json is null)
            {
                logger.LogInformation("Cache MISS {Key}", key);
                return default;
            }

            logger.LogInformation("Cache HIT {Key}", key);
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis GET failed for {Key}", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, CancellationToken ct)
    {
        try
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            await cache.SetStringAsync(key, json,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = _ttl }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis SET failed for {Key}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken ct)
    {
        try
        {
            await cache.RemoveAsync(key, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis REMOVE failed for {Key}", key);
        }
    }
}

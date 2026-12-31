using Domain.Moderation;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace Persistence.Moderation;

public class RedisRateLimitCounter : IRateLimitCounter
{
    private const string IncrementScript = """
        local current = redis.call('INCR', KEYS[1])
        if current == 1 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
        end
        return current
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly string _prefix;

    public RedisRateLimitCounter(IConnectionMultiplexer redis, IConfiguration configuration)
    {
        _redis = redis;
        _prefix = string.IsNullOrWhiteSpace(configuration["RateLimiting:RedisPrefix"])
            ? "ratelimit"
            : configuration["RateLimiting:RedisPrefix"]!.Trim();
    }

    public async Task<long> IncrementAsync(
        string key,
        TimeSpan window,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var db = _redis.GetDatabase();
        var result = await db.ScriptEvaluateAsync(
            IncrementScript,
            [Key(key)],
            [(long)Math.Max(1, window.TotalMilliseconds)]
        );
        return (long)result;
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _redis.GetDatabase().KeyExistsAsync(Key(key));
    }

    public async Task SetAsync(
        string key,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _redis.GetDatabase().StringSetAsync(Key(key), "1", ttl);
    }

    private string Key(string key) => $"{_prefix}:{key}";
}

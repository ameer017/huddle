using Domain.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Persistence.RateLimiting;

public class RedisRateLimitCounter : IRateLimitCounter
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(1);

    // One script, so a crash between the two commands cannot leave a counter that never expires.
    private const string IncrementScript = """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
        end
        return count
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly ILogger<RedisRateLimitCounter> _logger;
    private readonly string _prefix;

    public RedisRateLimitCounter(
        IConnectionMultiplexer redis,
        IConfiguration configuration,
        ILogger<RedisRateLimitCounter> logger
    )
    {
        _redis = redis;
        _logger = logger;
        _prefix = string.IsNullOrWhiteSpace(configuration["RateLimiting:RedisPrefix"])
            ? "huddle:ratelimit"
            : configuration["RateLimiting:RedisPrefix"]!.Trim();
    }

    public async Task<long?> IncrementAsync(
        string key,
        TimeSpan window,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // While disconnected, the client queues commands for seconds; do not hold requests for that.
        if (!_redis.IsConnected)
        {
            _logger.LogWarning("Redis is not connected. Rate limits apply per API instance.");
            return null;
        }

        try
        {
            var count = await _redis
                .GetDatabase()
                .ScriptEvaluateAsync(
                    IncrementScript,
                    [$"{_prefix}:{key}"],
                    [(long)window.TotalMilliseconds]
                )
                .WaitAsync(CommandTimeout, cancellationToken);
            return (long)count;
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            _logger.LogWarning(
                exception,
                "Redis rate limit counter failed. Rate limits apply per API instance."
            );
            return null;
        }
    }
}

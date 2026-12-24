using System.Threading.RateLimiting;

namespace API.RateLimiting;

public sealed class ApiRateLimitStore : IDisposable
{
    private readonly Dictionary<string, PartitionedRateLimiter<string>> _policies;

    public ApiRateLimitStore(IReadOnlyDictionary<string, int> permitLimits, TimeSpan window)
    {
        _policies = permitLimits.ToDictionary(
            pair => pair.Key,
            pair => CreateLimiter(pair.Value, window)
        );
    }

    public RateLimitPartition<string> GetHttpPartition(string policy, HttpContext context)
    {
        var key = ClientKey(context);
        return RateLimitPartition.Get(
            key,
            partitionKey => new PartitionRateLimiter(RequirePolicy(policy), partitionKey)
        );
    }

    public async ValueTask<bool> TryAcquireAsync(
        string policy,
        HttpContext? context,
        CancellationToken cancellationToken = default
    )
    {
        using var lease = await RequirePolicy(policy)
            .AcquireAsync(ClientKey(context), 1, cancellationToken);
        return lease.IsAcquired;
    }

    public void Dispose()
    {
        foreach (var limiter in _policies.Values)
        {
            limiter.Dispose();
        }
    }

    public static string ClientKey(HttpContext? context) =>
        context?.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private PartitionedRateLimiter<string> RequirePolicy(string policy)
    {
        if (_policies.TryGetValue(policy, out var limiter))
        {
            return limiter;
        }

        throw new InvalidOperationException($"Rate limit policy '{policy}' is not registered.");
    }

    private static PartitionedRateLimiter<string> CreateLimiter(int permitLimit, TimeSpan window) =>
        PartitionedRateLimiter.Create<string, string>(key =>
            RateLimitPartition.GetFixedWindowLimiter(
                key,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = window,
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }
            )
        );
}

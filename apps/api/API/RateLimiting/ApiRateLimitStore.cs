using System.Threading.RateLimiting;
using Domain.RateLimiting;

namespace API.RateLimiting;

public sealed class ApiRateLimitStore : IDisposable
{
    private readonly Dictionary<string, Policy> _policies;
    private readonly TimeSpan _window;
    private readonly IRateLimitCounter _counter;

    public ApiRateLimitStore(
        IReadOnlyDictionary<string, int> permitLimits,
        TimeSpan window,
        IRateLimitCounter counter
    )
    {
        _window = window;
        _counter = counter;
        _policies = permitLimits.ToDictionary(
            pair => pair.Key,
            pair => new Policy(pair.Value, CreateLimiter(pair.Value, window))
        );
    }

    public RateLimitPartition<string> GetHttpPartition(string policy, HttpContext context)
    {
        var key = ClientKey(context);
        return RateLimitPartition.Get(
            key,
            partitionKey => new PartitionRateLimiter(this, policy, partitionKey)
        );
    }

    public async ValueTask<bool> TryAcquireAsync(
        string policy,
        HttpContext? context,
        CancellationToken cancellationToken = default
    )
    {
        using var lease = await AcquireAsync(policy, ClientKey(context), cancellationToken);
        return lease.IsAcquired;
    }

    public async ValueTask<RateLimitLease> AcquireAsync(
        string policy,
        string clientKey,
        CancellationToken cancellationToken = default
    )
    {
        var limits = RequirePolicy(policy);
        var count = await _counter.IncrementAsync(
            $"{policy}:{clientKey}",
            _window,
            cancellationToken
        );
        if (count is null)
        {
            return await limits.Fallback.AcquireAsync(clientKey, 1, cancellationToken);
        }

        return count <= limits.PermitLimit
            ? SharedRateLimitLease.Acquired
            : SharedRateLimitLease.Rejected;
    }

    public void Dispose()
    {
        foreach (var policy in _policies.Values)
        {
            policy.Fallback.Dispose();
        }
    }

    public static string ClientKey(HttpContext? context) =>
        context?.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private Policy RequirePolicy(string policy)
    {
        if (_policies.TryGetValue(policy, out var limits))
        {
            return limits;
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

    private sealed record Policy(int PermitLimit, PartitionedRateLimiter<string> Fallback);
}

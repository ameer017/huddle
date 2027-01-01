using System.Threading.RateLimiting;

namespace API.RateLimiting;

internal sealed class PartitionRateLimiter : RateLimiter
{
    private readonly ApiRateLimitStore _store;
    private readonly string _policy;
    private readonly string _partitionKey;

    public PartitionRateLimiter(ApiRateLimitStore store, string policy, string partitionKey)
    {
        _store = store;
        _policy = policy;
        _partitionKey = partitionKey;
    }

    public override TimeSpan? IdleDuration => null;

    public override RateLimiterStatistics? GetStatistics() => null;

    // The middleware tries this synchronous path first, then AcquireAsyncCore when it is refused.
    // Refusing here without counting keeps the Redis call async and counts each request once.
    protected override RateLimitLease AttemptAcquireCore(int permitCount) =>
        SharedRateLimitLease.Rejected;

    protected override ValueTask<RateLimitLease> AcquireAsyncCore(
        int permitCount,
        CancellationToken cancellationToken
    ) => _store.AcquireAsync(_policy, _partitionKey, cancellationToken);
}

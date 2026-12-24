using System.Threading.RateLimiting;

namespace API.RateLimiting;

internal sealed class PartitionRateLimiter : RateLimiter
{
    private readonly PartitionedRateLimiter<string> _limiter;
    private readonly string _partitionKey;

    public PartitionRateLimiter(PartitionedRateLimiter<string> limiter, string partitionKey)
    {
        _limiter = limiter;
        _partitionKey = partitionKey;
    }

    public override TimeSpan? IdleDuration => null;

    public override RateLimiterStatistics? GetStatistics() => _limiter.GetStatistics(_partitionKey);

    protected override RateLimitLease AttemptAcquireCore(int permitCount) =>
        _limiter.AttemptAcquire(_partitionKey, permitCount);

    protected override ValueTask<RateLimitLease> AcquireAsyncCore(
        int permitCount,
        CancellationToken cancellationToken
    ) => _limiter.AcquireAsync(_partitionKey, permitCount, cancellationToken);
}

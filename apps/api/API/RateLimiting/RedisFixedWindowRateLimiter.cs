using System.Threading.RateLimiting;
using Domain.Moderation;

namespace API.RateLimiting;

internal sealed class RedisFixedWindowRateLimiter : RateLimiter
{
    private readonly IRateLimitCounter _counter;
    private readonly string _key;
    private readonly int _permitLimit;
    private readonly TimeSpan _window;

    public RedisFixedWindowRateLimiter(
        IRateLimitCounter counter,
        string key,
        int permitLimit,
        TimeSpan window
    )
    {
        _counter = counter;
        _key = key;
        _permitLimit = permitLimit;
        _window = window;
    }

    public override TimeSpan? IdleDuration => _window;

    public override RateLimiterStatistics? GetStatistics() => null;

    protected override RateLimitLease AttemptAcquireCore(int permitCount) =>
        AcquireAsyncCore(permitCount, CancellationToken.None).AsTask().GetAwaiter().GetResult();

    protected override async ValueTask<RateLimitLease> AcquireAsyncCore(
        int permitCount,
        CancellationToken cancellationToken
    )
    {
        if (permitCount != 1)
        {
            return new RedisRateLimitLease(false);
        }

        try
        {
            var current = await _counter.IncrementAsync(_key, _window, cancellationToken);
            return new RedisRateLimitLease(current <= _permitLimit);
        }
        catch (Exception)
        {
            return new RedisRateLimitLease(false);
        }
    }

    private sealed class RedisRateLimitLease : RateLimitLease
    {
        public RedisRateLimitLease(bool isAcquired)
        {
            IsAcquired = isAcquired;
        }

        public override bool IsAcquired { get; }

        public override IEnumerable<string> MetadataNames => [];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = null;
            return false;
        }
    }
}

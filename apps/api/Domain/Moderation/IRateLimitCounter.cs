namespace Domain.Moderation;

public interface IRateLimitCounter
{
    Task<long> IncrementAsync(
        string key,
        TimeSpan window,
        CancellationToken cancellationToken = default
    );

    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    Task SetAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default);
}

namespace Domain.RateLimiting;

public interface IRateLimitCounter
{
    /// <summary>
    /// Counts one hit in the current window and returns the total across every API instance,
    /// or null when the shared counter cannot be reached.
    /// </summary>
    Task<long?> IncrementAsync(
        string key,
        TimeSpan window,
        CancellationToken cancellationToken = default
    );
}

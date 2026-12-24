namespace Domain.Matchmaking;

public interface IMatchQueue
{
    Task<Guid?> GetGuestTicketIdAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<Guid> EnqueueAsync(MatchQueueEntry entry, CancellationToken cancellationToken = default);

    Task RemoveAsync(MatchQueueEntry entry, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListQueueKeysAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MatchQueueEntry>> ListAsync(
        string queueKey,
        CancellationToken cancellationToken = default
    );

    Task<IMatchQueueLock?> TryLockAsync(
        string queueKey,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    );
}

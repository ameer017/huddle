namespace Domain.Matchmaking;

public interface IMatchLobbyPresence
{
    Task JoinAsync(
        string connectionId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<MatchLobbyLeave?> LeaveAsync(
        string connectionId,
        CancellationToken cancellationToken = default
    );

    Task<bool> HasConnectionAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );

    Task StartGraceAsync(
        Guid guestSessionId,
        TimeSpan grace,
        CancellationToken cancellationToken = default
    );

    Task ClearGraceAsync(Guid guestSessionId, CancellationToken cancellationToken = default);

    Task<bool> HasGraceAsync(Guid guestSessionId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListGraceGuestsAsync(CancellationToken cancellationToken = default);

    Task MarkSeenAsync(Guid ticketId, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task<bool> HasSeenAsync(Guid ticketId, CancellationToken cancellationToken = default);

    Task MarkLobbyUsedAsync(Guid guestSessionId, CancellationToken cancellationToken = default);

    Task<bool> HasUsedLobbyAsync(Guid guestSessionId, CancellationToken cancellationToken = default);

    Task TouchRestAsync(
        Guid guestSessionId,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    );

    Task<bool> HasRestPresenceAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );
}

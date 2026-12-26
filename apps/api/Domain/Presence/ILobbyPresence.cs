namespace Domain.Presence;

public interface ILobbyPresence
{
    Task TouchAsync(
        Guid guestSessionId,
        LobbyPresenceGuest guest,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    );

    Task LeaveAsync(Guid guestSessionId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LobbyPresenceGuest>> ListAsync(
        CancellationToken cancellationToken = default
    );
}

namespace Domain.Chat;

public interface IRoomPresence
{
    Task JoinAsync(
        string connectionId,
        string roomPublicId,
        PresenceGuest guest,
        CancellationToken cancellationToken = default
    );

    Task RefreshAsync(string connectionId, CancellationToken cancellationToken = default);

    Task<PresenceLeave?> LeaveConnectionAsync(
        string connectionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<string>> ListConnectionIdsAsync(
        string roomPublicId,
        string guestPublicId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<string>> ListRoomConnectionIdsAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<RoomConnection>> ListRoomConnectionsAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<PresenceGuest>> ListAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    );

    Task SetTypingAsync(
        string roomPublicId,
        PresenceGuest guest,
        bool typing,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<PresenceGuest>> ListTypingAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    );
}

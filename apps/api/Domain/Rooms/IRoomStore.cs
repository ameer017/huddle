namespace Domain.Rooms;

public interface IRoomStore
{
    Task<Room?> GetByPublicIdAsync(string publicId, CancellationToken cancellationToken = default);

    Task<Room?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Room>> ListActivePublicAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<Room>> ListActiveForGuestAsync(
        Guid guestSessionId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    Task AddRoomAsync(Room room, CancellationToken cancellationToken = default);

    Task AddParticipantAsync(
        RoomParticipant participant,
        CancellationToken cancellationToken = default
    );

    Task AddInvitationAsync(
        RoomInvitation invitation,
        CancellationToken cancellationToken = default
    );

    Task<RoomParticipant?> GetActiveParticipantAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<RoomParticipant>> ListActiveParticipantsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    );

    Task<int> CountActiveParticipantsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyDictionary<Guid, int>> CountActiveParticipantsAsync(
        IReadOnlyCollection<Guid> roomIds,
        CancellationToken cancellationToken = default
    );

    Task<RoomInvitation?> GetInvitationByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<RoomInvitation>> ListInvitationsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    );

    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default
    );

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

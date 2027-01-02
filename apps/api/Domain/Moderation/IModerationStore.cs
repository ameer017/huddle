using Domain.Guests;

namespace Domain.Moderation;

public interface IModerationStore
{
    Task AddReportAsync(ModerationReport report, CancellationToken cancellationToken = default);

    Task AddBlockAsync(UserBlock block, CancellationToken cancellationToken = default);

    Task AddMuteAsync(UserMute mute, CancellationToken cancellationToken = default);

    Task AddBanAsync(RoomBan ban, CancellationToken cancellationToken = default);

    Task AddHostMuteAsync(RoomHostMute mute, CancellationToken cancellationToken = default);

    Task AddAuditAsync(ModerationAuditEvent auditEvent, CancellationToken cancellationToken = default);

    Task<bool> RemoveBlockAsync(
        Guid blockerGuestSessionId,
        Guid blockedGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<bool> RemoveMuteAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<UserBlock?> GetBlockAsync(
        Guid blockerGuestSessionId,
        Guid blockedGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<UserMute?> GetMuteAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<RoomBan?> GetBanAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<RoomHostMute?> GetHostMuteAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<ModerationReport?> GetReportAsync(
        Guid reporterGuestSessionId,
        Guid targetGuestSessionId,
        Guid roomId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<UserBlock>> ListBlocksForGuestAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<GuestSession>> ListBlockedGuestsAsync(
        Guid blockerGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<UserMute>> ListMutesByGuestAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<GuestSession>> ListMutedGuestsAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<ModerationAuditEvent>> ListAuditForRoomAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    );

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

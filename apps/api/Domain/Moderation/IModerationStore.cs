namespace Domain.Moderation;

public interface IModerationStore
{
    Task<UserBlock?> GetBlockAsync(
        Guid blockerGuestSessionId,
        Guid blockedGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task AddBlockAsync(UserBlock block, CancellationToken cancellationToken = default);

    Task RemoveBlockAsync(UserBlock block, CancellationToken cancellationToken = default);

    Task<UserMute?> GetMuteAsync(
        Guid roomId,
        Guid mutedByGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task AddMuteAsync(UserMute mute, CancellationToken cancellationToken = default);

    Task RemoveMuteAsync(UserMute mute, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

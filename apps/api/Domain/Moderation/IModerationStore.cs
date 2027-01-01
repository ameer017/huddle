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

    /// <summary>Guests the viewer has blocked anywhere or muted in this room.</summary>
    Task<IReadOnlyList<HiddenGuest>> ListHiddenGuestsAsync(
        Guid roomId,
        Guid viewerGuestSessionId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Guests in the room who have not blocked or muted the sender, sender included.</summary>
    Task<IReadOnlyList<string>> ListRecipientPublicIdsAsync(
        Guid roomId,
        Guid senderGuestSessionId,
        CancellationToken cancellationToken = default
    );

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

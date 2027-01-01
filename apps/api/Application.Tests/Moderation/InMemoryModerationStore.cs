using Domain.Moderation;

namespace Application.Tests.Moderation;

internal sealed class InMemoryModerationStore : IModerationStore
{
    public List<UserBlock> Blocks { get; } = [];
    public List<UserMute> Mutes { get; } = [];

    public Task<UserBlock?> GetBlockAsync(
        Guid blockerGuestSessionId,
        Guid blockedGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Blocks.FirstOrDefault(block =>
                block.BlockerGuestSessionId == blockerGuestSessionId
                && block.BlockedGuestSessionId == blockedGuestSessionId
            )
        );

    public Task AddBlockAsync(UserBlock block, CancellationToken cancellationToken = default)
    {
        Blocks.Add(block);
        return Task.CompletedTask;
    }

    public Task RemoveBlockAsync(UserBlock block, CancellationToken cancellationToken = default)
    {
        Blocks.Remove(block);
        return Task.CompletedTask;
    }

    public Task<UserMute?> GetMuteAsync(
        Guid roomId,
        Guid mutedByGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Mutes.FirstOrDefault(mute =>
                mute.RoomId == roomId
                && mute.MutedByGuestSessionId == mutedByGuestSessionId
                && mute.MutedGuestSessionId == mutedGuestSessionId
            )
        );

    public Task AddMuteAsync(UserMute mute, CancellationToken cancellationToken = default)
    {
        Mutes.Add(mute);
        return Task.CompletedTask;
    }

    public Task RemoveMuteAsync(UserMute mute, CancellationToken cancellationToken = default)
    {
        Mutes.Remove(mute);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<HiddenGuest>> ListHiddenGuestsAsync(
        Guid roomId,
        Guid viewerGuestSessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<HiddenGuest>>([]);

    public Task<IReadOnlyList<string>> ListRecipientPublicIdsAsync(
        Guid roomId,
        Guid senderGuestSessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<string>>([]);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

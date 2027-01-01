using Domain.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Moderation;

public class ModerationStore : IModerationStore
{
    private readonly HuddleDbContext _context;

    public ModerationStore(HuddleDbContext context)
    {
        _context = context;
    }

    public Task<UserBlock?> GetBlockAsync(
        Guid blockerGuestSessionId,
        Guid blockedGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        _context.UserBlocks.FirstOrDefaultAsync(
            block =>
                block.BlockerGuestSessionId == blockerGuestSessionId
                && block.BlockedGuestSessionId == blockedGuestSessionId,
            cancellationToken
        );

    public async Task AddBlockAsync(
        UserBlock block,
        CancellationToken cancellationToken = default
    )
    {
        await _context.UserBlocks.AddAsync(block, cancellationToken);
    }

    public Task RemoveBlockAsync(UserBlock block, CancellationToken cancellationToken = default)
    {
        _context.UserBlocks.Remove(block);
        return Task.CompletedTask;
    }

    public Task<UserMute?> GetMuteAsync(
        Guid roomId,
        Guid mutedByGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        _context.UserMutes.FirstOrDefaultAsync(
            mute =>
                mute.RoomId == roomId
                && mute.MutedByGuestSessionId == mutedByGuestSessionId
                && mute.MutedGuestSessionId == mutedGuestSessionId,
            cancellationToken
        );

    public async Task AddMuteAsync(UserMute mute, CancellationToken cancellationToken = default)
    {
        await _context.UserMutes.AddAsync(mute, cancellationToken);
    }

    public Task RemoveMuteAsync(UserMute mute, CancellationToken cancellationToken = default)
    {
        _context.UserMutes.Remove(mute);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);
}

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

    public async Task<IReadOnlyList<HiddenGuest>> ListHiddenGuestsAsync(
        Guid roomId,
        Guid viewerGuestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var blocked = _context
            .UserBlocks.Where(block => block.BlockerGuestSessionId == viewerGuestSessionId)
            .Select(block => block.BlockedGuestSessionId);
        var muted = _context
            .UserMutes.Where(mute =>
                mute.RoomId == roomId && mute.MutedByGuestSessionId == viewerGuestSessionId
            )
            .Select(mute => mute.MutedGuestSessionId);

        return await blocked
            .Union(muted)
            .Join(
                _context.GuestSessions,
                hiddenId => hiddenId,
                guest => guest.Id,
                (_, guest) => new HiddenGuest(guest.Id, guest.PublicId)
            )
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListRecipientPublicIdsAsync(
        Guid roomId,
        Guid senderGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .RoomParticipants.Where(participant =>
                participant.RoomId == roomId
                && participant.LeftAt == null
                && !_context.UserBlocks.Any(block =>
                    block.BlockerGuestSessionId == participant.GuestSessionId
                    && block.BlockedGuestSessionId == senderGuestSessionId
                )
                && !_context.UserMutes.Any(mute =>
                    mute.RoomId == roomId
                    && mute.MutedByGuestSessionId == participant.GuestSessionId
                    && mute.MutedGuestSessionId == senderGuestSessionId
                )
            )
            .Join(
                _context.GuestSessions,
                participant => participant.GuestSessionId,
                guest => guest.Id,
                (_, guest) => guest.PublicId
            )
            .ToListAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);
}

using Domain.Guests;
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

    public async Task AddReportAsync(
        ModerationReport report,
        CancellationToken cancellationToken = default
    )
    {
        await _context.ModerationReports.AddAsync(report, cancellationToken);
    }

    public async Task AddBlockAsync(UserBlock block, CancellationToken cancellationToken = default)
    {
        await _context.UserBlocks.AddAsync(block, cancellationToken);
    }

    public async Task AddMuteAsync(UserMute mute, CancellationToken cancellationToken = default)
    {
        await _context.UserMutes.AddAsync(mute, cancellationToken);
    }

    public async Task AddBanAsync(RoomBan ban, CancellationToken cancellationToken = default)
    {
        await _context.RoomBans.AddAsync(ban, cancellationToken);
    }

    public async Task AddHostMuteAsync(
        RoomHostMute mute,
        CancellationToken cancellationToken = default
    )
    {
        await _context.RoomHostMutes.AddAsync(mute, cancellationToken);
    }

    public async Task AddAuditAsync(
        ModerationAuditEvent auditEvent,
        CancellationToken cancellationToken = default
    )
    {
        await _context.ModerationAuditEvents.AddAsync(auditEvent, cancellationToken);
    }

    public async Task<bool> RemoveBlockAsync(
        Guid blockerGuestSessionId,
        Guid blockedGuestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var removed = await _context
            .UserBlocks.Where(block =>
                block.BlockerGuestSessionId == blockerGuestSessionId
                && block.BlockedGuestSessionId == blockedGuestSessionId
            )
            .ExecuteDeleteAsync(cancellationToken);
        return removed > 0;
    }

    public async Task<bool> RemoveMuteAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var removed = await _context
            .UserMutes.Where(mute =>
                mute.RoomId == roomId
                && mute.MuterGuestSessionId == muterGuestSessionId
                && mute.MutedGuestSessionId == mutedGuestSessionId
            )
            .ExecuteDeleteAsync(cancellationToken);
        return removed > 0;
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

    public Task<UserMute?> GetMuteAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        _context.UserMutes.FirstOrDefaultAsync(
            mute =>
                mute.RoomId == roomId
                && mute.MuterGuestSessionId == muterGuestSessionId
                && mute.MutedGuestSessionId == mutedGuestSessionId,
            cancellationToken
        );

    public Task<RoomHostMute?> GetHostMuteAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        _context.RoomHostMutes.FirstOrDefaultAsync(
            mute => mute.RoomId == roomId && mute.GuestSessionId == guestSessionId,
            cancellationToken
        );

    public Task<ModerationReport?> GetReportAsync(
        Guid reporterGuestSessionId,
        Guid targetGuestSessionId,
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        _context
            .ModerationReports.Include(report => report.Context.OrderBy(message => message.Sequence))
            .FirstOrDefaultAsync(
                report =>
                    report.ReporterGuestSessionId == reporterGuestSessionId
                    && report.TargetGuestSessionId == targetGuestSessionId
                    && report.RoomId == roomId,
                cancellationToken
            );

    public Task<RoomBan?> GetBanAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        _context.RoomBans.FirstOrDefaultAsync(
            ban => ban.RoomId == roomId && ban.GuestSessionId == guestSessionId,
            cancellationToken
        );

    public async Task<IReadOnlyList<UserBlock>> ListBlocksForGuestAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        return await _context
            .UserBlocks.Where(block =>
                block.BlockerGuestSessionId == guestSessionId
                || block.BlockedGuestSessionId == guestSessionId
            )
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GuestSession>> ListBlockedGuestsAsync(
        Guid blockerGuestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var blocked = await _context
            .UserBlocks.AsNoTracking()
            .Where(block => block.BlockerGuestSessionId == blockerGuestSessionId)
            .Join(
                _context.GuestSessions,
                block => block.BlockedGuestSessionId,
                guest => guest.Id,
                (block, guest) => new { block.CreatedAt, Guest = guest }
            )
            .ToListAsync(cancellationToken);

        // SQLite cannot order by DateTimeOffset.
        return blocked.OrderByDescending(item => item.CreatedAt).Select(item => item.Guest).ToList();
    }

    public async Task<IReadOnlyList<UserMute>> ListMutesByGuestAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        return await _context
            .UserMutes.Where(mute =>
                mute.RoomId == roomId && mute.MuterGuestSessionId == muterGuestSessionId
            )
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GuestSession>> ListMutedGuestsAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var muted = await _context
            .UserMutes.AsNoTracking()
            .Where(mute =>
                mute.RoomId == roomId && mute.MuterGuestSessionId == muterGuestSessionId
            )
            .Join(
                _context.GuestSessions,
                mute => mute.MutedGuestSessionId,
                guest => guest.Id,
                (mute, guest) => new { mute.CreatedAt, Guest = guest }
            )
            .ToListAsync(cancellationToken);

        // SQLite cannot order by DateTimeOffset.
        return muted.OrderByDescending(item => item.CreatedAt).Select(item => item.Guest).ToList();
    }

    public async Task<IReadOnlyList<ModerationAuditEvent>> ListAuditForRoomAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    )
    {
        return await _context
            .ModerationAuditEvents.Where(auditEvent => auditEvent.RoomId == roomId)
            .OrderBy(auditEvent => auditEvent.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);
}

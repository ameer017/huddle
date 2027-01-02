using Domain.Guests;
using Domain.Moderation;

namespace Application.Tests.Moderation;

internal sealed class InMemoryModerationStore : IModerationStore
{
    private readonly IReadOnlyList<GuestSession> _guests;

    public InMemoryModerationStore(IReadOnlyList<GuestSession>? guests = null)
    {
        _guests = guests ?? [];
    }

    public List<ModerationReport> Reports { get; } = [];
    public List<UserBlock> Blocks { get; } = [];
    public List<UserMute> Mutes { get; } = [];
    public List<RoomBan> Bans { get; } = [];
    public List<RoomHostMute> HostMutes { get; } = [];
    public List<ModerationAuditEvent> Audit { get; } = [];

    public Task AddReportAsync(
        ModerationReport report,
        CancellationToken cancellationToken = default
    )
    {
        Reports.Add(report);
        return Task.CompletedTask;
    }

    public Task AddBlockAsync(UserBlock block, CancellationToken cancellationToken = default)
    {
        Blocks.Add(block);
        return Task.CompletedTask;
    }

    public Task AddMuteAsync(UserMute mute, CancellationToken cancellationToken = default)
    {
        Mutes.Add(mute);
        return Task.CompletedTask;
    }

    public Task AddBanAsync(RoomBan ban, CancellationToken cancellationToken = default)
    {
        Bans.Add(ban);
        return Task.CompletedTask;
    }

    public Task AddHostMuteAsync(RoomHostMute mute, CancellationToken cancellationToken = default)
    {
        HostMutes.Add(mute);
        return Task.CompletedTask;
    }

    public Task AddAuditAsync(
        ModerationAuditEvent auditEvent,
        CancellationToken cancellationToken = default
    )
    {
        Audit.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task<bool> RemoveBlockAsync(
        Guid blockerGuestSessionId,
        Guid blockedGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Blocks.RemoveAll(block =>
                block.BlockerGuestSessionId == blockerGuestSessionId
                && block.BlockedGuestSessionId == blockedGuestSessionId
            ) > 0
        );

    public Task<bool> RemoveMuteAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Mutes.RemoveAll(mute =>
                mute.RoomId == roomId
                && mute.MuterGuestSessionId == muterGuestSessionId
                && mute.MutedGuestSessionId == mutedGuestSessionId
            ) > 0
        );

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

    public Task<UserMute?> GetMuteAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        Guid mutedGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Mutes.FirstOrDefault(mute =>
                mute.RoomId == roomId
                && mute.MuterGuestSessionId == muterGuestSessionId
                && mute.MutedGuestSessionId == mutedGuestSessionId
            )
        );

    public Task<RoomHostMute?> GetHostMuteAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            HostMutes.FirstOrDefault(mute =>
                mute.RoomId == roomId && mute.GuestSessionId == guestSessionId
            )
        );

    public Task<ModerationReport?> GetReportAsync(
        Guid reporterGuestSessionId,
        Guid targetGuestSessionId,
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Reports.FirstOrDefault(report =>
                report.ReporterGuestSessionId == reporterGuestSessionId
                && report.TargetGuestSessionId == targetGuestSessionId
                && report.RoomId == roomId
            )
        );

    public Task<RoomBan?> GetBanAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            Bans.FirstOrDefault(ban => ban.RoomId == roomId && ban.GuestSessionId == guestSessionId)
        );

    public Task<IReadOnlyList<UserBlock>> ListBlocksForGuestAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<UserBlock>>(
            Blocks
                .Where(block =>
                    block.BlockerGuestSessionId == guestSessionId
                    || block.BlockedGuestSessionId == guestSessionId
                )
                .ToList()
        );

    public Task<IReadOnlyList<GuestSession>> ListBlockedGuestsAsync(
        Guid blockerGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<GuestSession>>(
            Blocks
                .Where(block => block.BlockerGuestSessionId == blockerGuestSessionId)
                .OrderByDescending(block => block.CreatedAt)
                .Select(block => _guests.Single(guest => guest.Id == block.BlockedGuestSessionId))
                .ToList()
        );

    public Task<IReadOnlyList<UserMute>> ListMutesByGuestAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<UserMute>>(
            Mutes
                .Where(mute =>
                    mute.RoomId == roomId && mute.MuterGuestSessionId == muterGuestSessionId
                )
                .ToList()
        );

    public Task<IReadOnlyList<GuestSession>> ListMutedGuestsAsync(
        Guid roomId,
        Guid muterGuestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<GuestSession>>(
            Mutes
                .Where(mute =>
                    mute.RoomId == roomId && mute.MuterGuestSessionId == muterGuestSessionId
                )
                .OrderByDescending(mute => mute.CreatedAt)
                .Select(mute => _guests.Single(guest => guest.Id == mute.MutedGuestSessionId))
                .ToList()
        );

    public Task<IReadOnlyList<ModerationAuditEvent>> ListAuditForRoomAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<ModerationAuditEvent>>(
            Audit.Where(auditEvent => auditEvent.RoomId == roomId).ToList()
        );

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

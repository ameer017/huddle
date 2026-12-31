using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Moderation.Command;

public sealed class HostMuteParticipant
{
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly SharedRoom _shared;
    private readonly AuditWriter _audit;
    private readonly IModerationStore _moderation;
    private readonly TimeProvider _clock;

    public HostMuteParticipant(
        IRoomStore rooms,
        GuestSessionLookup sessions,
        RoomAccess access,
        SharedRoom shared,
        AuditWriter audit,
        IModerationStore moderation,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _sessions = sessions;
        _access = access;
        _shared = shared;
        _audit = audit;
        _moderation = moderation;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        string publicId,
        string? targetPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                var (room, membership) = await _access.RequireMembershipAsync(publicId, guest, ct);
                HostAccess.RequireHost(room, membership, guest);
                var (_, target) = await _shared.RequireAsync(
                    guest,
                    room.PublicId,
                    targetPublicId,
                    ct
                );
                var targetMembership = await _rooms.GetActiveParticipantAsync(room.Id, target.Id, ct);
                if (targetMembership is null)
                {
                    throw new ModerationTargetNotFoundException();
                }

                targetMembership.Mute();
                var existingMute = await _moderation.GetHostMuteAsync(room.Id, target.Id, ct);
                if (existingMute is null)
                {
                    await _moderation.AddHostMuteAsync(
                        new RoomHostMute(
                            _clock.GetUtcNow(),
                            Guid.NewGuid(),
                            room.Id,
                            target.Id
                        ),
                        ct
                    );
                }

                await _audit.WriteAsync(
                    guest.Id,
                    AuditActions.HostMute,
                    target.Id,
                    room.Id,
                    ct
                );
                await _rooms.SaveChangesAsync(ct);
                await _moderation.SaveChangesAsync(ct);
            },
            cancellationToken
        );
    }
}

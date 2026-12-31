using Application.Activities.Command;
using Application.Activities.Core;
using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Moderation.Command;

public sealed class KickParticipant
{
    private readonly IRoomStore _rooms;
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly SharedRoom _shared;
    private readonly AuditWriter _audit;
    private readonly AbandonActivity _abandon;
    private readonly TimeProvider _clock;

    public KickParticipant(
        IRoomStore rooms,
        IModerationStore moderation,
        GuestSessionLookup sessions,
        RoomAccess access,
        SharedRoom shared,
        AuditWriter audit,
        AbandonActivity abandon,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _moderation = moderation;
        _sessions = sessions;
        _access = access;
        _shared = shared;
        _audit = audit;
        _abandon = abandon;
        _clock = clock;
    }

    public async Task<GuestProfile> ExecuteAsync(
        string? rawToken,
        string publicId,
        string? targetPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        GuestProfile? kicked = null;
        var (preview, membership) = await _access.RequireMembershipAsync(
            publicId,
            guest,
            cancellationToken
        );
        HostAccess.RequireHost(preview, membership, guest);

        await using (await ActivityRoomGate.AcquireAsync(preview.Id, cancellationToken))
        {
            await _rooms.ExecuteInTransactionAsync(
                async ct =>
                {
                    var (room, hostMembership) = await _access.RequireMembershipAsync(
                        publicId,
                        guest,
                        ct
                    );
                    HostAccess.RequireHost(room, hostMembership, guest);
                    var (_, target) = await _shared.RequireAsync(
                        guest,
                        room.PublicId,
                        targetPublicId,
                        ct
                    );
                    kicked = GuestSessionLookup.ToProfile(target);
                    var targetMembership = await _rooms.GetActiveParticipantAsync(
                        room.Id,
                        target.Id,
                        ct
                    );
                    if (targetMembership is null)
                    {
                        throw new ModerationTargetNotFoundException();
                    }

                    var now = _clock.GetUtcNow();
                    targetMembership.Leave(now);
                    var remaining = (await _rooms.ListActiveParticipantsAsync(room.Id, ct))
                        .Where(participant => participant.Id != targetMembership.Id)
                        .ToList();
                    if (remaining.Count == 0)
                    {
                        room.ClearHost();
                    }
                    else
                    {
                        room.Touch();
                    }

                    var existingBan = await _moderation.GetBanAsync(room.Id, target.Id, ct);
                    if (existingBan is null)
                    {
                        await _moderation.AddBanAsync(
                            new RoomBan(now, Guid.NewGuid(), room.Id, target.Id),
                            ct
                        );
                    }

                    await _audit.WriteAsync(guest.Id, AuditActions.Kick, target.Id, room.Id, ct);
                    await _audit.WriteAsync(guest.Id, AuditActions.Ban, target.Id, room.Id, ct);
                    await _rooms.SaveChangesAsync(ct);
                    await _moderation.SaveChangesAsync(ct);
                    await _abandon.SyncMembershipAsync(room.Id, target.Id, ct);
                },
                cancellationToken
            );
        }

        return kicked!;
    }
}

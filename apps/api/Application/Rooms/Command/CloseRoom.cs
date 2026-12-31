using Application.Activities.Command;
using Application.Activities.Core;
using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Rooms.Command;

public sealed class CloseRoom
{
    private readonly IRoomStore _rooms;
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly AbandonActivity _abandon;
    private readonly AuditWriter _audit;
    private readonly TimeProvider _clock;

    public CloseRoom(
        IRoomStore rooms,
        IModerationStore moderation,
        GuestSessionLookup sessions,
        RoomAccess access,
        AbandonActivity abandon,
        AuditWriter audit,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _moderation = moderation;
        _sessions = sessions;
        _access = access;
        _abandon = abandon;
        _audit = audit;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (preview, _) = await _access.RequireMembershipAsync(publicId, guest, cancellationToken);

        await using (await ActivityRoomGate.AcquireAsync(preview.Id, cancellationToken))
        {
        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                var (room, membership) = await _access.RequireMembershipAsync(publicId, guest, ct);
                if (room.Type != RoomType.Private)
                {
                    throw new RoomAccessDeniedException();
                }

                if (membership.Role != RoomRole.Host || room.HostGuestSessionId != guest.Id)
                {
                    throw new RoomAccessDeniedException();
                }

                var now = _clock.GetUtcNow();
                try
                {
                    room.Close(now);
                }
                catch (InvalidOperationException)
                {
                    throw new RoomNotJoinableException();
                }

                var invitations = await _rooms.ListInvitationsAsync(room.Id, ct);
                foreach (var invitation in invitations)
                {
                    invitation.Revoke(now);
                    await _audit.WriteAsync(
                        guest.Id,
                        AuditActions.InvitationRevoke,
                        null,
                        room.Id,
                        ct
                    );
                }

                await _audit.WriteAsync(guest.Id, AuditActions.Close, null, room.Id, ct);
                await _rooms.SaveChangesAsync(ct);
                await _moderation.SaveChangesAsync(ct);
                await _abandon.ForRoomAsync(room.Id, ct);
            },
            cancellationToken
        );
        }
    }
}

using Application.Activities.Command;
using Application.Activities.Core;
using Application.Guests.Core;
using Application.Matchmaking.Command;
using Application.Rooms.Core;
using Domain.Rooms;

namespace Application.Rooms.Command;

public sealed class LeaveRoom
{
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly DeclineMatch _decline;
    private readonly AbandonActivity _abandon;
    private readonly TimeProvider _clock;

    public LeaveRoom(
        IRoomStore rooms,
        GuestSessionLookup sessions,
        RoomAccess access,
        DeclineMatch decline,
        AbandonActivity abandon,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _sessions = sessions;
        _access = access;
        _decline = decline;
        _abandon = abandon;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (current, _) = await _access.RequireMembershipAsync(publicId, guest, cancellationToken);
        if (current.IsMatched)
        {
            await _decline.ExecuteAsync(rawToken, cancellationToken);
            return;
        }

        await using (await ActivityRoomGate.AcquireAsync(current.Id, cancellationToken))
        {
        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                var (room, membership) = await _access.RequireMembershipAsync(
                    publicId,
                    guest,
                    ct
                );
                var remaining = (await _rooms.ListActiveParticipantsAsync(room.Id, ct))
                    .Where(participant => participant.Id != membership.Id)
                    .ToList();
                var now = _clock.GetUtcNow();
                membership.Leave(now);

                if (remaining.Count == 0)
                {
                    if (room.Type == RoomType.Private && room.IsActive(now))
                    {
                        room.Close(now);
                        await RevokeInvitationsAsync(room.Id, now, ct);
                    }
                    else
                    {
                        room.ClearHost();
                    }
                }
                else if (membership.Role == RoomRole.Host || room.HostGuestSessionId == guest.Id)
                {
                    var nextHost = remaining[0];
                    nextHost.MakeHost();
                    room.AssignHost(nextHost.GuestSessionId);
                }
                else
                {
                    room.Touch();
                }

                await _rooms.SaveChangesAsync(ct);
                await _abandon.SyncMembershipAsync(room.Id, guest.Id, ct);
            },
            cancellationToken
        );
        }
    }

    private async Task RevokeInvitationsAsync(
        Guid roomId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var invitations = await _rooms.ListInvitationsAsync(roomId, cancellationToken);
        foreach (var invitation in invitations)
        {
            invitation.Revoke(now);
        }
    }
}

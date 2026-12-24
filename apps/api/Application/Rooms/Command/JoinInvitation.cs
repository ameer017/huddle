using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Rooms;

namespace Application.Rooms.Command;

public sealed class JoinInvitation
{
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _sessions;
    private readonly IRoomTokenService _tokens;
    private readonly RoomMembership _membership;
    private readonly TimeProvider _clock;

    public JoinInvitation(
        IRoomStore rooms,
        GuestSessionLookup sessions,
        IRoomTokenService tokens,
        RoomMembership membership,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _sessions = sessions;
        _tokens = tokens;
        _membership = membership;
        _clock = clock;
    }

    public async Task<RoomSummary> ExecuteAsync(
        string? rawToken,
        string? invitationToken,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        if (string.IsNullOrWhiteSpace(invitationToken))
        {
            throw new RoomNotFoundException();
        }

        var token = invitationToken.Trim();
        RoomSummary? summary = null;
        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                var now = _clock.GetUtcNow();
                var invitation = await _rooms.GetInvitationByTokenHashAsync(
                    _tokens.HashToken(token),
                    ct
                );
                if (invitation is null || !invitation.IsValid(now))
                {
                    throw new RoomNotFoundException();
                }

                var room = await _rooms.GetByIdAsync(invitation.RoomId, ct);
                if (room is null || !room.IsPrivate)
                {
                    throw new RoomNotFoundException();
                }

                room.RefreshStatus(now);
                if (!room.IsActive(now))
                {
                    throw new RoomNotFoundException();
                }

                var existing = await _rooms.GetActiveParticipantAsync(room.Id, guest.Id, ct);
                summary = await _membership.JoinAsync(room, guest.Id, ct);
                if (existing is null)
                {
                    invitation.RecordUse(now);
                    await _rooms.SaveChangesAsync(ct);
                }
            },
            cancellationToken
        );

        return summary!;
    }
}

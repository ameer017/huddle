using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Rooms.Command;

public sealed class ReissueInvitation
{
    private readonly IRoomStore _rooms;
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly IRoomTokenService _tokens;
    private readonly AuditWriter _audit;
    private readonly TimeProvider _clock;

    public ReissueInvitation(
        IRoomStore rooms,
        IModerationStore moderation,
        GuestSessionLookup sessions,
        RoomAccess access,
        IRoomTokenService tokens,
        AuditWriter audit,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _moderation = moderation;
        _sessions = sessions;
        _access = access;
        _tokens = tokens;
        _audit = audit;
        _clock = clock;
    }

    public async Task<CreatedRoom> ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        string? invitationToken = null;
        Room? room = null;
        var occupancy = 0;

        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                var (current, membership) = await _access.RequireMembershipAsync(
                    publicId,
                    guest,
                    ct
                );
                if (current.Type != RoomType.Private)
                {
                    throw new RoomAccessDeniedException();
                }

                if (membership.Role != RoomRole.Host || current.HostGuestSessionId != guest.Id)
                {
                    throw new RoomAccessDeniedException();
                }

                var now = _clock.GetUtcNow();
                if (!current.IsActive(now))
                {
                    throw new RoomNotJoinableException();
                }

                var invitations = await _rooms.ListInvitationsAsync(current.Id, ct);
                foreach (var invitation in invitations)
                {
                    invitation.Revoke(now);
                    await _audit.WriteAsync(
                        guest.Id,
                        AuditActions.InvitationRevoke,
                        null,
                        current.Id,
                        ct
                    );
                }

                invitationToken = _tokens.CreateInvitationToken();
                await _rooms.AddInvitationAsync(
                    new RoomInvitation(
                        Guid.NewGuid(),
                        current.Id,
                        _tokens.HashToken(invitationToken),
                        guest.Id,
                        current.ExpiresAt
                    ),
                    ct
                );
                await _rooms.SaveChangesAsync(ct);
                await _moderation.SaveChangesAsync(ct);
                room = current;
                occupancy = await _rooms.CountActiveParticipantsAsync(current.Id, ct);
            },
            cancellationToken
        );

        return CreatedRoom.From(RoomMapper.ToSummary(room!, occupancy), invitationToken);
    }
}

using Application.Chat.Core;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Chat;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Chat.Queries;

public sealed class GetRoomSnapshot
{
    private readonly IRoomStore _rooms;
    private readonly IGuestSessionStore _guests;
    private readonly IRoomPresence _presence;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly ChatHistory _history;
    private readonly AcceptMatch _accept;
    private readonly RoomSafety _safety;
    private readonly TimeProvider _clock;

    public GetRoomSnapshot(
        IRoomStore rooms,
        IGuestSessionStore guests,
        IRoomPresence presence,
        GuestSessionLookup sessions,
        RoomAccess access,
        ChatHistory history,
        AcceptMatch accept,
        RoomSafety safety,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _guests = guests;
        _presence = presence;
        _sessions = sessions;
        _access = access;
        _history = history;
        _accept = accept;
        _safety = safety;
        _clock = clock;
    }

    public async Task<RoomSnapshot> ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (room, membership) = await _access.RequireMembershipAsync(
            publicId,
            guest,
            cancellationToken
        );
        await _accept.ForRoomAsync(guest.Id, room, cancellationToken);
        var now = _clock.GetUtcNow();
        if (!room.IsActive(now))
        {
            throw new RoomNotJoinableException();
        }

        var participants = await _rooms.ListActiveParticipantsAsync(room.Id, cancellationToken);
        var hidden = await _safety.HiddenGuestIdsAsync(guest.Id, room.Id, cancellationToken);
        var hiddenPublicIds = await PublicIdsAsync(hidden, cancellationToken);
        var views = await ListParticipantsAsync(participants, hidden, cancellationToken);
        var stored = await _history.PruneAndListAsync(room, now, cancellationToken);
        var visibleMessages = stored
            .Where(message =>
                message.SenderGuestSessionId == guest.Id
                || !hidden.Contains(message.SenderGuestSessionId)
            )
            .ToList();
        var messages = await _history.ToViewsAsync(visibleMessages, cancellationToken);
        var occupancy = participants.Count;
        var presence = (await _presence.ListAsync(room.PublicId, cancellationToken))
            .Where(person =>
                person.PublicId == guest.PublicId || !hiddenPublicIds.Contains(person.PublicId)
            )
            .ToList();
        var typing = (await _presence.ListTypingAsync(room.PublicId, cancellationToken))
            .Where(person =>
                person.PublicId == guest.PublicId || !hiddenPublicIds.Contains(person.PublicId)
            )
            .ToList();

        var isMuted =
            membership.IsMuted
            || await _safety.IsHostMutedAsync(room.Id, guest.Id, cancellationToken);

        return new RoomSnapshot(
            RoomMapper.ToSummary(room, occupancy),
            views,
            messages,
            presence,
            typing,
            isMuted
        );
    }

    private async Task<IReadOnlyList<RoomParticipantView>> ListParticipantsAsync(
        IReadOnlyList<RoomParticipant> participants,
        IReadOnlySet<Guid> hidden,
        CancellationToken cancellationToken
    )
    {
        var views = new List<RoomParticipantView>();
        foreach (var participant in participants)
        {
            if (hidden.Contains(participant.GuestSessionId))
            {
                continue;
            }

            var session = await _guests.GetByIdAsync(participant.GuestSessionId, cancellationToken);
            if (session?.Nickname is null || session.AvatarId is null)
            {
                continue;
            }

            views.Add(
                new RoomParticipantView(
                    session.PublicId,
                    session.Nickname,
                    session.AvatarId,
                    RoomMapper.ToApiValue(participant.Role),
                    participant.JoinedAt
                )
            );
        }

        return views;
    }

    private async Task<HashSet<string>> PublicIdsAsync(
        IReadOnlySet<Guid> guestSessionIds,
        CancellationToken cancellationToken
    )
    {
        var publicIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var guestSessionId in guestSessionIds)
        {
            var session = await _guests.GetByIdAsync(guestSessionId, cancellationToken);
            if (session is not null)
            {
                publicIds.Add(session.PublicId);
            }
        }

        return publicIds;
    }
}

using Application.Chat.Core;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Rooms.Core;
using Domain.Chat;
using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Chat.Queries;

public sealed class GetRoomSnapshot
{
    private readonly IRoomStore _rooms;
    private readonly IGuestSessionStore _guests;
    private readonly IRoomPresence _presence;
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly ChatHistory _history;
    private readonly AcceptMatch _accept;
    private readonly TimeProvider _clock;

    public GetRoomSnapshot(
        IRoomStore rooms,
        IGuestSessionStore guests,
        IRoomPresence presence,
        IModerationStore moderation,
        GuestSessionLookup sessions,
        RoomAccess access,
        ChatHistory history,
        AcceptMatch accept,
        TimeProvider clock
    )
    {
        _rooms = rooms;
        _guests = guests;
        _presence = presence;
        _moderation = moderation;
        _sessions = sessions;
        _access = access;
        _history = history;
        _accept = accept;
        _clock = clock;
    }

    public async Task<RoomSnapshot> ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (room, _) = await _access.RequireMembershipAsync(publicId, guest, cancellationToken);
        await _accept.ForRoomAsync(guest.Id, room, cancellationToken);
        var now = _clock.GetUtcNow();
        if (!room.IsActive(now))
        {
            throw new RoomNotJoinableException();
        }

        var participants = await ListParticipantsAsync(room.Id, cancellationToken);
        var hidden = await _moderation.ListHiddenGuestsAsync(room.Id, guest.Id, cancellationToken);
        var hiddenIds = hidden.Select(person => person.Id).ToHashSet();
        var hiddenPublicIds = hidden.Select(person => person.PublicId).ToHashSet();
        var retained = await _history.PruneAndListAsync(room, now, cancellationToken);
        var messages = await _history.ToViewsAsync(
            retained.Where(message => !hiddenIds.Contains(message.SenderGuestSessionId)).ToList(),
            cancellationToken
        );
        var typing = await _presence.ListTypingAsync(room.PublicId, cancellationToken);
        var occupancy = participants.Count;

        return new RoomSnapshot(
            RoomMapper.ToSummary(room, occupancy),
            participants,
            messages,
            await _presence.ListAsync(room.PublicId, cancellationToken),
            typing.Where(person => !hiddenPublicIds.Contains(person.PublicId)).ToList()
        );
    }

    private async Task<IReadOnlyList<RoomParticipantView>> ListParticipantsAsync(
        Guid roomId,
        CancellationToken cancellationToken
    )
    {
        var participants = await _rooms.ListActiveParticipantsAsync(roomId, cancellationToken);
        var views = new List<RoomParticipantView>();
        foreach (var participant in participants)
        {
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
}

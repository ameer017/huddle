using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Rooms.Queries;

public sealed class ListParticipants
{
    private readonly IRoomStore _rooms;
    private readonly IGuestSessionStore _guests;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;

    public ListParticipants(
        IRoomStore rooms,
        IGuestSessionStore guests,
        GuestSessionLookup sessions,
        RoomAccess access
    )
    {
        _rooms = rooms;
        _guests = guests;
        _sessions = sessions;
        _access = access;
    }

    public async Task<IReadOnlyList<RoomParticipantView>> ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var room = await _access.RequireVisibleAsync(publicId, guest, cancellationToken);
        var participants = await _rooms.ListActiveParticipantsAsync(room.Id, cancellationToken);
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

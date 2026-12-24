using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Rooms.Core;
using Domain.Rooms;

namespace Application.Rooms.Queries;

public sealed class GetRoom
{
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly AcceptMatch _accept;

    public GetRoom(
        IRoomStore rooms,
        GuestSessionLookup sessions,
        RoomAccess access,
        AcceptMatch accept
    )
    {
        _rooms = rooms;
        _sessions = sessions;
        _access = access;
        _accept = accept;
    }

    public async Task<RoomSummary> ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var room = await _access.RequireVisibleAsync(publicId, guest, cancellationToken);
        await _accept.ForRoomAsync(guest.Id, room, cancellationToken);
        var occupancy = await _rooms.CountActiveParticipantsAsync(room.Id, cancellationToken);
        return RoomMapper.ToSummary(room, occupancy);
    }
}

using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Rooms;

namespace Application.Rooms.Queries;

public sealed class ListPublicRooms
{
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _sessions;
    private readonly TimeProvider _clock;

    public ListPublicRooms(IRoomStore rooms, GuestSessionLookup sessions, TimeProvider clock)
    {
        _rooms = rooms;
        _sessions = sessions;
        _clock = clock;
    }

    public async Task<IReadOnlyList<RoomSummary>> ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var rooms = await _rooms.ListActivePublicAsync(_clock.GetUtcNow(), cancellationToken);
        var occupancy = await _rooms.CountActiveParticipantsAsync(
            rooms.Select(room => room.Id).ToList(),
            cancellationToken
        );

        return rooms
            .Select(room =>
                RoomMapper.ToSummary(room, occupancy.TryGetValue(room.Id, out var count) ? count : 0)
            )
            .ToList();
    }
}

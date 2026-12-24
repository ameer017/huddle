using Application.Guests.Core;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Rooms.Core;

public sealed class RoomAccess
{
    private readonly IRoomStore _rooms;
    private readonly TimeProvider _clock;

    public RoomAccess(IRoomStore rooms, TimeProvider clock)
    {
        _rooms = rooms;
        _clock = clock;
    }

    public async Task<Room> RequireVisibleAsync(
        string publicId,
        GuestSession guest,
        CancellationToken cancellationToken = default
    )
    {
        var room = await LoadAsync(publicId, cancellationToken);
        if (!room.IsPrivate)
        {
            return room;
        }

        var membership = await _rooms.GetActiveParticipantAsync(
            room.Id,
            guest.Id,
            cancellationToken
        );
        if (membership is null)
        {
            throw new RoomNotFoundException();
        }

        return room;
    }

    public async Task<Room> RequirePublicAsync(
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var room = await LoadAsync(publicId, cancellationToken);
        if (room.IsPrivate)
        {
            throw new RoomNotFoundException();
        }

        return room;
    }

    public async Task<(Room Room, RoomParticipant Membership)> RequireMembershipAsync(
        string publicId,
        GuestSession guest,
        CancellationToken cancellationToken = default
    )
    {
        var room = await LoadAsync(publicId, cancellationToken);
        var membership = await _rooms.GetActiveParticipantAsync(
            room.Id,
            guest.Id,
            cancellationToken
        );
        if (membership is null)
        {
            throw new RoomNotFoundException();
        }

        return (room, membership);
    }

    public async Task<Room> LoadAsync(string publicId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(publicId))
        {
            throw new RoomNotFoundException();
        }

        var room = await _rooms.GetByPublicIdAsync(publicId.Trim(), cancellationToken);
        if (room is null)
        {
            throw new RoomNotFoundException();
        }

        var now = _clock.GetUtcNow();
        var previous = room.Status;
        room.RefreshStatus(now);
        if (room.Status != previous)
        {
            await _rooms.SaveChangesAsync(cancellationToken);
        }

        return room;
    }
}

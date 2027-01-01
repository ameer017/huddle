using Application.Rooms.Core;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Moderation.Core;

public sealed class RoomPeers
{
    private readonly IRoomStore _rooms;
    private readonly IGuestSessionStore _guests;
    private readonly RoomAccess _access;

    public RoomPeers(IRoomStore rooms, IGuestSessionStore guests, RoomAccess access)
    {
        _rooms = rooms;
        _guests = guests;
        _access = access;
    }

    public async Task<(Room Room, GuestSession Target)> RequireAsync(
        string roomPublicId,
        GuestSession guest,
        string targetPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var (room, _) = await _access.RequireMembershipAsync(
            roomPublicId,
            guest,
            cancellationToken
        );
        var target = await _guests.GetByPublicIdAsync(targetPublicId.Trim(), cancellationToken);
        if (target is null)
        {
            throw new ParticipantNotFoundException();
        }

        // Same error as an unknown guest, so callers can't probe who exists outside the room.
        var membership = await _rooms.GetActiveParticipantAsync(
            room.Id,
            target.Id,
            cancellationToken
        );
        if (membership is null)
        {
            throw new ParticipantNotFoundException();
        }

        return (room, target);
    }
}

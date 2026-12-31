using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Moderation.Core;

public sealed class SharedRoom
{
    private readonly IGuestSessionStore _guests;
    private readonly RoomAccess _access;

    public SharedRoom(IGuestSessionStore guests, RoomAccess access)
    {
        _guests = guests;
        _access = access;
    }

    public async Task<(Room Room, GuestSession Target)> RequireAsync(
        GuestSession actor,
        string? roomPublicId,
        string? targetPublicId,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(roomPublicId) || string.IsNullOrWhiteSpace(targetPublicId))
        {
            throw new ModerationTargetNotFoundException();
        }

        var (room, _) = await _access.RequireMembershipAsync(roomPublicId.Trim(), actor, cancellationToken);
        var target = await _guests.GetByPublicIdAsync(targetPublicId.Trim(), cancellationToken);
        if (target is null || target.Id == actor.Id)
        {
            throw new ModerationTargetNotFoundException();
        }

        try
        {
            await _access.RequireMembershipAsync(room.PublicId, target, cancellationToken);
        }
        catch (RoomNotFoundException)
        {
            throw new ModerationTargetNotFoundException();
        }

        return (room, target);
    }
}

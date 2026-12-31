using Application.Rooms.Core;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Moderation.Core;

public sealed class HostAccess
{
    public static void RequireHost(Room room, RoomParticipant membership, GuestSession guest)
    {
        if (room.IsMatched || room.HostGuestSessionId is null)
        {
            throw new RoomAccessDeniedException();
        }

        if (membership.Role != RoomRole.Host || room.HostGuestSessionId != guest.Id)
        {
            throw new RoomAccessDeniedException();
        }
    }
}

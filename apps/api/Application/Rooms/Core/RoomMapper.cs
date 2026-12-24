using Domain.Rooms;

namespace Application.Rooms.Core;

public static class RoomMapper
{
    public static RoomSummary ToSummary(Room room, int occupancy) =>
        new(
            room.PublicId,
            room.Title,
            ToApiValue(room.Type),
            room.Capacity,
            occupancy,
            ToApiValue(room.Status),
            room.ExpiresAt
        );

    public static string ToApiValue(RoomType type) =>
        type switch
        {
            RoomType.Public => "public",
            RoomType.Private => "private",
            RoomType.Matched => "matched",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown room type.")
        };

    public static string ToApiValue(RoomStatus status) =>
        status switch
        {
            RoomStatus.Active => "active",
            RoomStatus.Closed => "closed",
            RoomStatus.Expired => "expired",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown room status.")
        };

    public static string ToApiValue(RoomRole role) =>
        role switch
        {
            RoomRole.Host => "host",
            RoomRole.Member => "member",
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown room role.")
        };

    public static RoomType ParseType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            throw new ArgumentException("Room type must be public or private.", nameof(type));
        }

        if (string.Equals(type, "public", StringComparison.OrdinalIgnoreCase))
        {
            return RoomType.Public;
        }

        if (string.Equals(type, "private", StringComparison.OrdinalIgnoreCase))
        {
            return RoomType.Private;
        }

        throw new ArgumentException("Room type must be public or private.", nameof(type));
    }
}

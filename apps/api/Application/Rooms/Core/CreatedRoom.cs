namespace Application.Rooms.Core;

public sealed record CreatedRoom(
    string PublicId,
    string Title,
    string Type,
    int Capacity,
    int Occupancy,
    string Status,
    DateTimeOffset ExpiresAt,
    string? InvitationToken
)
{
    public static CreatedRoom From(RoomSummary room, string? invitationToken) =>
        new(
            room.PublicId,
            room.Title,
            room.Type,
            room.Capacity,
            room.Occupancy,
            room.Status,
            room.ExpiresAt,
            invitationToken
        );
}

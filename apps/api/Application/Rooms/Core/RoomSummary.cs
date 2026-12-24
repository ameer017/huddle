namespace Application.Rooms.Core;

public sealed record RoomSummary(
    string PublicId,
    string Title,
    string Type,
    int Capacity,
    int Occupancy,
    string Status,
    DateTimeOffset ExpiresAt
);

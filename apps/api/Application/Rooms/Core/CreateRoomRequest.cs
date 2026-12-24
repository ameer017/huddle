namespace Application.Rooms.Core;

public sealed record CreateRoomRequest(string Title, string Type, int? Capacity);

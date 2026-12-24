namespace Domain.Chat;

public sealed record PresenceLeave(string RoomPublicId, PresenceGuest Guest, bool LastConnection);

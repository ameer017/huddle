namespace Application.Rooms.Core;

public sealed record RoomParticipantView(
    string PublicId,
    string Nickname,
    string AvatarId,
    string Role,
    DateTimeOffset JoinedAt
);

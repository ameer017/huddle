namespace Application.Moderation.Core;

public sealed record ModerationTargetRequest(string? GuestPublicId, string? RoomPublicId);

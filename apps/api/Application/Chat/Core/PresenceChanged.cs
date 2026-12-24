namespace Application.Chat.Core;

public sealed record PresenceChanged(
    string PublicId,
    string Nickname,
    string AvatarId,
    string State
);

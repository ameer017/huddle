namespace Application.Chat.Core;

public sealed record TypingChanged(
    string PublicId,
    string Nickname,
    string AvatarId,
    bool Typing
);

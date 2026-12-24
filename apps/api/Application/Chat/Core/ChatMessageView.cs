namespace Application.Chat.Core;

public sealed record ChatMessageView(
    string SenderPublicId,
    string Nickname,
    string AvatarId,
    string Body,
    DateTimeOffset CreatedAt
);

namespace Application.Chat.Core;

public sealed record SentMessage(ChatMessageView Message, IReadOnlyList<string> RecipientPublicIds);

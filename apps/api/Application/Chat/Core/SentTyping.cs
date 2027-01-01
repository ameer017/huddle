using Domain.Chat;

namespace Application.Chat.Core;

public sealed record SentTyping(PresenceGuest Guest, IReadOnlyList<string> RecipientPublicIds);

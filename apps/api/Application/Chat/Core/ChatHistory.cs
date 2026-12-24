using Domain.Chat;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Chat.Core;

public sealed class ChatHistory
{
    private readonly IMessageStore _messages;
    private readonly IGuestSessionStore _guests;

    public ChatHistory(IMessageStore messages, IGuestSessionStore guests)
    {
        _messages = messages;
        _guests = guests;
    }

    public async Task<IReadOnlyList<Message>> PruneAndListAsync(
        Room room,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        var stored = await _messages.ListByRoomAsync(room.Id, cancellationToken);
        var lastActivity = MessageRetention.LastActivityAt(room, stored);
        var expired = stored
            .Where(message => !MessageRetention.IsRetained(message, room, now, lastActivity))
            .ToList();
        if (expired.Count > 0)
        {
            await _messages.RemoveAsync(expired, cancellationToken);
            await _messages.SaveChangesAsync(cancellationToken);
        }

        return stored
            .Where(message => MessageRetention.IsRetained(message, room, now, lastActivity))
            .OrderBy(message => message.CreatedAt)
            .ToList();
    }

    public async Task<IReadOnlyList<ChatMessageView>> ToViewsAsync(
        IReadOnlyList<Message> messages,
        CancellationToken cancellationToken = default
    )
    {
        var recent = messages.TakeLast(MessageLimits.RecentMessageCount).ToList();
        var views = new List<ChatMessageView>();
        foreach (var message in recent)
        {
            var sender = await _guests.GetByIdAsync(message.SenderGuestSessionId, cancellationToken);
            if (sender?.Nickname is null || sender.AvatarId is null)
            {
                continue;
            }

            views.Add(
                new ChatMessageView(
                    sender.PublicId,
                    sender.Nickname,
                    sender.AvatarId,
                    message.Body,
                    message.CreatedAt
                )
            );
        }

        return views;
    }
}

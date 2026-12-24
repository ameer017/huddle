using Domain.Rooms;

namespace Domain.Chat;

public static class MessageRetention
{
    public static bool IsRetained(
        Message message,
        Room room,
        DateTimeOffset now,
        DateTimeOffset lastActivityAt
    )
    {
        if (!message.IsVisible)
        {
            return false;
        }

        if (room.Type == RoomType.Private || room.IsPrivate)
        {
            return now < room.ExpiresAt.Add(MessageLimits.PrivateAfterExpiry);
        }

        if (now - lastActivityAt >= MessageLimits.PublicInactivity)
        {
            return false;
        }

        return message.CreatedAt > now.Subtract(MessageLimits.PublicMaximum);
    }

    public static DateTimeOffset LastActivityAt(Room room, IEnumerable<Message> messages)
    {
        var latest = room.CreatedAt;
        foreach (var message in messages)
        {
            if (message.IsVisible && message.CreatedAt > latest)
            {
                latest = message.CreatedAt;
            }
        }

        return latest;
    }
}

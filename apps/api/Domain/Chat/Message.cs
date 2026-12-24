namespace Domain.Chat;

public class Message
{
    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public Guid SenderGuestSessionId { get; private set; }
    public string Body { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }

    public Message(
        DateTimeOffset now,
        Guid id,
        Guid roomId,
        Guid senderGuestSessionId,
        string body
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (roomId == Guid.Empty)
        {
            throw new ArgumentException("Room is required.", nameof(roomId));
        }

        if (senderGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Sender is required.", nameof(senderGuestSessionId));
        }

        Id = id;
        RoomId = roomId;
        SenderGuestSessionId = senderGuestSessionId;
        Body = NormalizeBody(body);
        CreatedAt = now;
        DeletedAt = null;
    }

    private Message()
    {
        Body = null!;
    }

    public bool IsVisible => DeletedAt is null;

    public void Delete(DateTimeOffset now)
    {
        DeletedAt ??= now;
    }

    public static string NormalizeBody(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new ArgumentException("Message is required.", nameof(body));
        }

        var cleanText = body.Trim();
        if (
            cleanText.Length < MessageLimits.MinBodyLength
            || cleanText.Length > MessageLimits.MaxBodyLength
        )
        {
            throw new ArgumentException("Message must be 1 to 500 characters.", nameof(body));
        }

        foreach (var character in cleanText)
        {
            if (char.IsControl(character) && character is not ('\n' or '\r' or '\t'))
            {
                throw new ArgumentException("Message contains invalid characters.", nameof(body));
            }
        }

        return cleanText;
    }
}

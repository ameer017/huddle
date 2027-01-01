namespace Domain.Moderation;

public class UserMute
{
    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public Guid MutedGuestSessionId { get; private set; }
    public Guid MutedByGuestSessionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public UserMute(
        DateTimeOffset now,
        Guid id,
        Guid roomId,
        Guid mutedGuestSessionId,
        Guid mutedByGuestSessionId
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

        if (mutedGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Muted guest is required.", nameof(mutedGuestSessionId));
        }

        if (mutedByGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Muting guest is required.", nameof(mutedByGuestSessionId));
        }

        if (mutedGuestSessionId == mutedByGuestSessionId)
        {
            throw new ArgumentException(
                "Guests cannot mute themselves.",
                nameof(mutedGuestSessionId)
            );
        }

        Id = id;
        RoomId = roomId;
        MutedGuestSessionId = mutedGuestSessionId;
        MutedByGuestSessionId = mutedByGuestSessionId;
        CreatedAt = now;
    }

    private UserMute()
    {
    }
}

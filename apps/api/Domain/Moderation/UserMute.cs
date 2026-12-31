namespace Domain.Moderation;

public class UserMute
{
    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public Guid MuterGuestSessionId { get; private set; }
    public Guid MutedGuestSessionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public UserMute(
        DateTimeOffset now,
        Guid id,
        Guid roomId,
        Guid muterGuestSessionId,
        Guid mutedGuestSessionId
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

        if (muterGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Muter is required.", nameof(muterGuestSessionId));
        }

        if (mutedGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Muted guest is required.", nameof(mutedGuestSessionId));
        }

        if (muterGuestSessionId == mutedGuestSessionId)
        {
            throw new ArgumentException("A guest cannot mute themselves.", nameof(mutedGuestSessionId));
        }

        Id = id;
        RoomId = roomId;
        MuterGuestSessionId = muterGuestSessionId;
        MutedGuestSessionId = mutedGuestSessionId;
        CreatedAt = now;
    }

    private UserMute()
    {
    }
}

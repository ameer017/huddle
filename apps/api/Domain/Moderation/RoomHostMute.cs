namespace Domain.Moderation;

public class RoomHostMute
{
    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public Guid GuestSessionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public RoomHostMute(DateTimeOffset now, Guid id, Guid roomId, Guid guestSessionId)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (roomId == Guid.Empty)
        {
            throw new ArgumentException("Room is required.", nameof(roomId));
        }

        if (guestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Guest is required.", nameof(guestSessionId));
        }

        Id = id;
        RoomId = roomId;
        GuestSessionId = guestSessionId;
        CreatedAt = now;
    }

    private RoomHostMute()
    {
    }
}

namespace Domain.Rooms;

public class RoomParticipant
{
    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public Guid GuestSessionId { get; private set; }
    public RoomRole Role { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
    public DateTimeOffset? LeftAt { get; private set; }
    public bool IsMuted { get; private set; }

    public RoomParticipant(
        DateTimeOffset now,
        Guid id,
        Guid roomId,
        Guid guestSessionId,
        RoomRole role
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

        if (guestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Guest is required.", nameof(guestSessionId));
        }

        Id = id;
        RoomId = roomId;
        GuestSessionId = guestSessionId;
        Role = role;
        JoinedAt = now;
        LeftAt = null;
        IsMuted = false;
    }

    private RoomParticipant()
    {
    }

    public bool IsActive => LeftAt is null;

    public void Leave(DateTimeOffset now)
    {
        if (LeftAt is not null)
        {
            return;
        }

        LeftAt = now;
    }

    public void MakeHost()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Participant is not active.");
        }

        Role = RoomRole.Host;
    }

    public void MakeMember()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Participant is not active.");
        }

        Role = RoomRole.Member;
    }

    public void Mute()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Participant is not active.");
        }

        IsMuted = true;
    }

    public void Unmute()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Participant is not active.");
        }

        IsMuted = false;
    }
}

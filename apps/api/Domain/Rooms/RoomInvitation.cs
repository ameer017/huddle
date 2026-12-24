namespace Domain.Rooms;

public class RoomInvitation
{
    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public string TokenHash { get; private set; }
    public Guid CreatedByGuestSessionId { get; private set; }
    public int? MaxUses { get; private set; }
    public int UseCount { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public RoomInvitation(
        Guid id,
        Guid roomId,
        string tokenHash,
        Guid createdByGuestSessionId,
        DateTimeOffset expiresAt,
        int? maxUses = null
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

        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new ArgumentException("Token Hash cannot be blank.", nameof(tokenHash));
        }

        if (createdByGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Creator is required.", nameof(createdByGuestSessionId));
        }

        if (maxUses is <= 0)
        {
            throw new ArgumentException("Max uses must be positive.", nameof(maxUses));
        }

        Id = id;
        RoomId = roomId;
        TokenHash = tokenHash.Trim();
        CreatedByGuestSessionId = createdByGuestSessionId;
        MaxUses = maxUses;
        UseCount = 0;
        ExpiresAt = expiresAt;
        RevokedAt = null;
    }

    private RoomInvitation()
    {
        TokenHash = null!;
    }

    public bool IsValid(DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return false;
        }

        if (now >= ExpiresAt)
        {
            return false;
        }

        return MaxUses is null || UseCount < MaxUses;
    }

    public void RecordUse(DateTimeOffset now)
    {
        if (!IsValid(now))
        {
            throw new InvalidOperationException("Invitation is not valid.");
        }

        UseCount++;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
    }
}

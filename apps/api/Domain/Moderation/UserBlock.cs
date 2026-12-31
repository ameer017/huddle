namespace Domain.Moderation;

public class UserBlock
{
    public Guid Id { get; private set; }
    public Guid BlockerGuestSessionId { get; private set; }
    public Guid BlockedGuestSessionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public UserBlock(
        DateTimeOffset now,
        Guid id,
        Guid blockerGuestSessionId,
        Guid blockedGuestSessionId
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (blockerGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Blocker is required.", nameof(blockerGuestSessionId));
        }

        if (blockedGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Blocked guest is required.", nameof(blockedGuestSessionId));
        }

        if (blockerGuestSessionId == blockedGuestSessionId)
        {
            throw new ArgumentException("A guest cannot block themselves.", nameof(blockedGuestSessionId));
        }

        Id = id;
        BlockerGuestSessionId = blockerGuestSessionId;
        BlockedGuestSessionId = blockedGuestSessionId;
        CreatedAt = now;
    }

    private UserBlock()
    {
    }
}

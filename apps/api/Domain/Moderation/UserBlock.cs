namespace Domain.Moderation;

public class UserBlock
{
    public Guid BlockerGuestSessionId { get; private set; }
    public Guid BlockedGuestSessionId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public UserBlock(DateTimeOffset now, Guid blockerGuestSessionId, Guid blockedGuestSessionId)
    {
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
            throw new ArgumentException(
                "Guests cannot block themselves.",
                nameof(blockedGuestSessionId)
            );
        }

        BlockerGuestSessionId = blockerGuestSessionId;
        BlockedGuestSessionId = blockedGuestSessionId;
        CreatedAt = now;
    }

    private UserBlock()
    {
    }
}

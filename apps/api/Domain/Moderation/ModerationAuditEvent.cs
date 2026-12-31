namespace Domain.Moderation;

public class ModerationAuditEvent
{
    public Guid Id { get; private set; }
    public Guid ActorGuestSessionId { get; private set; }
    public string Action { get; private set; }
    public Guid? TargetGuestSessionId { get; private set; }
    public Guid? RoomId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public ModerationAuditEvent(
        DateTimeOffset now,
        Guid id,
        Guid actorGuestSessionId,
        string action,
        Guid? targetGuestSessionId,
        Guid? roomId
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (actorGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Actor is required.", nameof(actorGuestSessionId));
        }

        if (string.IsNullOrWhiteSpace(action))
        {
            throw new ArgumentException("Action is required.", nameof(action));
        }

        Id = id;
        ActorGuestSessionId = actorGuestSessionId;
        Action = action.Trim();
        TargetGuestSessionId = targetGuestSessionId;
        RoomId = roomId;
        CreatedAt = now;
    }

    private ModerationAuditEvent()
    {
        Action = null!;
    }
}

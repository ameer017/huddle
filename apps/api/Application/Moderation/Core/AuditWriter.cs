using Domain.Moderation;

namespace Application.Moderation.Core;

public sealed class AuditWriter
{
    private readonly IModerationStore _moderation;
    private readonly TimeProvider _clock;

    public AuditWriter(IModerationStore moderation, TimeProvider clock)
    {
        _moderation = moderation;
        _clock = clock;
    }

    public Task WriteAsync(
        Guid actorGuestSessionId,
        string action,
        Guid? targetGuestSessionId,
        Guid? roomId,
        CancellationToken cancellationToken = default
    ) =>
        _moderation.AddAuditAsync(
            new ModerationAuditEvent(
                _clock.GetUtcNow(),
                Guid.NewGuid(),
                actorGuestSessionId,
                action,
                targetGuestSessionId,
                roomId
            ),
            cancellationToken
        );
}

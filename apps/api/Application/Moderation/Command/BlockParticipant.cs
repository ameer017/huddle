using Application.Guests.Core;
using Application.Moderation.Core;
using Domain.Moderation;

namespace Application.Moderation.Command;

public sealed class BlockParticipant
{
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly SharedRoom _shared;
    private readonly AuditWriter _audit;
    private readonly TimeProvider _clock;

    public BlockParticipant(
        IModerationStore moderation,
        GuestSessionLookup sessions,
        SharedRoom shared,
        AuditWriter audit,
        TimeProvider clock
    )
    {
        _moderation = moderation;
        _sessions = sessions;
        _shared = shared;
        _audit = audit;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        ModerationTargetRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var (room, target) = await _shared.RequireAsync(
            guest,
            request.RoomPublicId,
            request.GuestPublicId,
            cancellationToken
        );
        var existing = await _moderation.GetBlockAsync(guest.Id, target.Id, cancellationToken);
        if (existing is not null)
        {
            return;
        }

        await _moderation.AddBlockAsync(
            new UserBlock(_clock.GetUtcNow(), Guid.NewGuid(), guest.Id, target.Id),
            cancellationToken
        );
        await _audit.WriteAsync(guest.Id, AuditActions.Block, target.Id, room.Id, cancellationToken);
        await _moderation.SaveChangesAsync(cancellationToken);
    }
}

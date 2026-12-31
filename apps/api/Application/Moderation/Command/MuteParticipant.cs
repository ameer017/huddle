using Application.Guests.Core;
using Application.Moderation.Core;
using Domain.Moderation;

namespace Application.Moderation.Command;

public sealed class MuteParticipant
{
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly SharedRoom _shared;
    private readonly AuditWriter _audit;
    private readonly TimeProvider _clock;

    public MuteParticipant(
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
        var existing = await _moderation.GetMuteAsync(
            room.Id,
            guest.Id,
            target.Id,
            cancellationToken
        );
        if (existing is not null)
        {
            return;
        }

        await _moderation.AddMuteAsync(
            new UserMute(_clock.GetUtcNow(), Guid.NewGuid(), room.Id, guest.Id, target.Id),
            cancellationToken
        );
        await _audit.WriteAsync(guest.Id, AuditActions.Mute, target.Id, room.Id, cancellationToken);
        await _moderation.SaveChangesAsync(cancellationToken);
    }
}

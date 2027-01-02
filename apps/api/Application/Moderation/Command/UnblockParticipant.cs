using Application.Guests.Core;
using Application.Moderation.Core;
using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Moderation.Command;

public sealed class UnblockParticipant
{
    private readonly IModerationStore _moderation;
    private readonly IGuestSessionStore _guests;
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _sessions;
    private readonly AuditWriter _audit;

    public UnblockParticipant(
        IModerationStore moderation,
        IGuestSessionStore guests,
        IRoomStore rooms,
        GuestSessionLookup sessions,
        AuditWriter audit
    )
    {
        _moderation = moderation;
        _guests = guests;
        _rooms = rooms;
        _sessions = sessions;
        _audit = audit;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        string guestPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var target = await _guests.GetByPublicIdAsync(guestPublicId.Trim(), cancellationToken);
        // An unknown guest looks the same as one who was never blocked.
        if (target is null)
        {
            return;
        }

        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                if (!await _moderation.RemoveBlockAsync(guest.Id, target.Id, ct))
                {
                    return;
                }

                await _audit.WriteAsync(guest.Id, AuditActions.Unblock, target.Id, null, ct);
                await _moderation.SaveChangesAsync(ct);
            },
            cancellationToken
        );
    }
}

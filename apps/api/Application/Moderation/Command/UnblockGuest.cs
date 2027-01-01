using Application.Guests.Core;
using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Moderation.Command;

public sealed class UnblockGuest
{
    private readonly IRoomStore _rooms;
    private readonly IModerationStore _moderation;
    private readonly IGuestSessionStore _guests;
    private readonly GuestSessionLookup _sessions;

    public UnblockGuest(
        IRoomStore rooms,
        IModerationStore moderation,
        IGuestSessionStore guests,
        GuestSessionLookup sessions
    )
    {
        _rooms = rooms;
        _moderation = moderation;
        _guests = guests;
        _sessions = sessions;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        string targetPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                // An unknown guest ends like one who isn't blocked, so callers can't tell who exists.
                var target = await _guests.GetByPublicIdAsync(targetPublicId.Trim(), ct);
                if (target is null)
                {
                    return;
                }

                var existing = await _moderation.GetBlockAsync(guest.Id, target.Id, ct);
                if (existing is null)
                {
                    return;
                }

                await _moderation.RemoveBlockAsync(existing, ct);
                await _moderation.SaveChangesAsync(ct);
            },
            cancellationToken
        );
    }
}

using Application.Guests.Core;
using Application.Moderation.Core;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Moderation.Command;

public sealed class UnblockGuest
{
    private readonly IRoomStore _rooms;
    private readonly IModerationStore _moderation;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomPeers _peers;

    public UnblockGuest(
        IRoomStore rooms,
        IModerationStore moderation,
        GuestSessionLookup sessions,
        RoomPeers peers
    )
    {
        _rooms = rooms;
        _moderation = moderation;
        _sessions = sessions;
        _peers = peers;
    }

    public async Task ExecuteAsync(
        string? rawToken,
        string roomPublicId,
        string targetPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                var (_, target) = await _peers.RequireAsync(
                    roomPublicId,
                    guest,
                    targetPublicId,
                    ct
                );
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

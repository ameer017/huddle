using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Moderation.Core;

public sealed class RoomSafety
{
    private readonly IModerationStore _moderation;
    private readonly IGuestSessionStore _guests;
    private readonly IRoomStore _rooms;

    public RoomSafety(IModerationStore moderation, IGuestSessionStore guests, IRoomStore rooms)
    {
        _moderation = moderation;
        _guests = guests;
        _rooms = rooms;
    }

    public async Task<bool> CanReceiveAsync(
        Guid viewerGuestSessionId,
        Guid senderGuestSessionId,
        Guid roomId,
        CancellationToken cancellationToken = default
    )
    {
        if (viewerGuestSessionId == senderGuestSessionId)
        {
            return true;
        }

        if (await IsBlockedEitherWayAsync(viewerGuestSessionId, senderGuestSessionId, cancellationToken))
        {
            return false;
        }

        var mute = await _moderation.GetMuteAsync(
            roomId,
            viewerGuestSessionId,
            senderGuestSessionId,
            cancellationToken
        );
        return mute is null;
    }

    public async Task<bool> CanReceivePublicAsync(
        string viewerPublicId,
        string senderPublicId,
        string roomPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var viewer = await _guests.GetByPublicIdAsync(viewerPublicId, cancellationToken);
        var sender = await _guests.GetByPublicIdAsync(senderPublicId, cancellationToken);
        var room = await _rooms.GetByPublicIdAsync(roomPublicId, cancellationToken);
        if (viewer is null || sender is null || room is null)
        {
            return false;
        }

        var membership = await _rooms.GetActiveParticipantAsync(
            room.Id,
            viewer.Id,
            cancellationToken
        );
        if (membership is null)
        {
            return false;
        }

        if (string.Equals(viewerPublicId, senderPublicId, StringComparison.Ordinal))
        {
            return true;
        }

        return await CanReceiveAsync(viewer.Id, sender.Id, room.Id, cancellationToken);
    }

    public async Task<IReadOnlySet<Guid>> HiddenGuestIdsAsync(
        Guid viewerGuestSessionId,
        Guid roomId,
        CancellationToken cancellationToken = default
    )
    {
        var hidden = new HashSet<Guid>();
        var blocks = await _moderation.ListBlocksForGuestAsync(viewerGuestSessionId, cancellationToken);
        foreach (var block in blocks)
        {
            hidden.Add(
                block.BlockerGuestSessionId == viewerGuestSessionId
                    ? block.BlockedGuestSessionId
                    : block.BlockerGuestSessionId
            );
        }

        var mutes = await _moderation.ListMutesByGuestAsync(
            roomId,
            viewerGuestSessionId,
            cancellationToken
        );
        foreach (var mute in mutes)
        {
            hidden.Add(mute.MutedGuestSessionId);
        }

        return hidden;
    }

    public async Task EnsureNotBannedAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var ban = await _moderation.GetBanAsync(roomId, guestSessionId, cancellationToken);
        if (ban is not null)
        {
            throw new RoomBannedException();
        }
    }

    public async Task<bool> IsHostMutedAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var mute = await _moderation.GetHostMuteAsync(roomId, guestSessionId, cancellationToken);
        return mute is not null;
    }

    private async Task<bool> IsBlockedEitherWayAsync(
        Guid firstGuestSessionId,
        Guid secondGuestSessionId,
        CancellationToken cancellationToken
    )
    {
        var forward = await _moderation.GetBlockAsync(
            firstGuestSessionId,
            secondGuestSessionId,
            cancellationToken
        );
        if (forward is not null)
        {
            return true;
        }

        var reverse = await _moderation.GetBlockAsync(
            secondGuestSessionId,
            firstGuestSessionId,
            cancellationToken
        );
        return reverse is not null;
    }
}

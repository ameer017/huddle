using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Rooms;

namespace Application.Rooms.Command;

public sealed class JoinPublicRoom
{
    private readonly IRoomStore _rooms;
    private readonly GuestSessionLookup _sessions;
    private readonly RoomAccess _access;
    private readonly RoomMembership _membership;

    public JoinPublicRoom(
        IRoomStore rooms,
        GuestSessionLookup sessions,
        RoomAccess access,
        RoomMembership membership
    )
    {
        _rooms = rooms;
        _sessions = sessions;
        _access = access;
        _membership = membership;
    }

    public async Task<RoomSummary> ExecuteAsync(
        string? rawToken,
        string publicId,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        RoomSummary? summary = null;

        await _rooms.ExecuteInTransactionAsync(
            async ct =>
            {
                var room = await _access.RequirePublicAsync(publicId, ct);
                summary = await _membership.JoinAsync(room, guest.Id, ct);
            },
            cancellationToken
        );

        return summary!;
    }
}

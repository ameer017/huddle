using Application.Chat.Core;
using Application.Guests.Core;
using Domain.Chat;
using Microsoft.AspNetCore.SignalR;

namespace API.Chat;

public sealed class RoomHubNotifier
{
    private readonly IHubContext<RoomHub> _hub;
    private readonly IRoomPresence _presence;

    public RoomHubNotifier(IHubContext<RoomHub> hub, IRoomPresence presence)
    {
        _hub = hub;
        _presence = presence;
    }

    public async Task NotifyLeftAsync(
        string roomPublicId,
        GuestProfile profile,
        CancellationToken cancellationToken = default
    )
    {
        if (profile.Nickname is null || profile.AvatarId is null)
        {
            return;
        }

        var connections = await _presence.ListConnectionIdsAsync(
            roomPublicId,
            profile.PublicId,
            cancellationToken
        );
        foreach (var connectionId in connections)
        {
            await _hub.Groups.RemoveFromGroupAsync(
                connectionId,
                RoomHub.GroupName(roomPublicId),
                cancellationToken
            );
            await _presence.LeaveConnectionAsync(connectionId, cancellationToken);
        }

        await _hub
            .Clients.Group(RoomHub.GroupName(roomPublicId))
            .SendAsync(
                "PresenceChanged",
                new PresenceChanged(profile.PublicId, profile.Nickname, profile.AvatarId, "left"),
                cancellationToken
            );
    }

    public async Task NotifyClosedAsync(
        string roomPublicId,
        CancellationToken cancellationToken = default
    )
    {
        await _hub
            .Clients.Group(RoomHub.GroupName(roomPublicId))
            .SendAsync("RoomClosed", roomPublicId, cancellationToken);

        var connections = await _presence.ListRoomConnectionIdsAsync(
            roomPublicId,
            cancellationToken
        );
        foreach (var connectionId in connections)
        {
            await _hub.Groups.RemoveFromGroupAsync(
                connectionId,
                RoomHub.GroupName(roomPublicId),
                cancellationToken
            );
            await _presence.LeaveConnectionAsync(connectionId, cancellationToken);
        }
    }
}

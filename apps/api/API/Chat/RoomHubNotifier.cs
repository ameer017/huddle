using Application.Chat.Core;
using Application.Guests.Core;
using Domain.Chat;
using Microsoft.AspNetCore.SignalR;

namespace API.Chat;

public sealed class RoomHubNotifier
{
    private static readonly TimeSpan GroupTimeout = TimeSpan.FromSeconds(1);

    private readonly IHubContext<RoomHub> _hub;
    private readonly IRoomPresence _presence;
    private readonly ILogger<RoomHubNotifier> _logger;

    public RoomHubNotifier(
        IHubContext<RoomHub> hub,
        IRoomPresence presence,
        ILogger<RoomHubNotifier> logger
    )
    {
        _hub = hub;
        _presence = presence;
        _logger = logger;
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
            await Task.WhenAll(
                RemoveFromGroupAsync(
                    connectionId,
                    RoomHub.GroupName(roomPublicId),
                    cancellationToken
                ),
                RemoveFromGroupAsync(
                    connectionId,
                    RoomHub.GuestGroupName(roomPublicId, profile.PublicId),
                    cancellationToken
                )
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
            await RemoveFromGroupAsync(
                connectionId,
                RoomHub.GroupName(roomPublicId),
                cancellationToken
            );
            await _presence.LeaveConnectionAsync(connectionId, cancellationToken);
        }
    }

    private async Task RemoveFromGroupAsync(
        string connectionId,
        string groupName,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _hub
                .Groups.RemoveFromGroupAsync(connectionId, groupName, cancellationToken)
                .WaitAsync(GroupTimeout, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Skipped a stale room connection while updating SignalR groups."
            );
        }
    }
}

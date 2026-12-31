using Application.Chat.Core;
using Application.Guests.Core;
using Application.Moderation.Core;
using Domain.Chat;
using Microsoft.AspNetCore.SignalR;

namespace API.Chat;

public sealed class RoomHubNotifier
{
    private static readonly TimeSpan GroupTimeout = TimeSpan.FromSeconds(1);

    private readonly IHubContext<RoomHub> _hub;
    private readonly IRoomPresence _presence;
    private readonly RoomPresenceHeartbeat _heartbeat;
    private readonly RoomSafety _safety;
    private readonly ILogger<RoomHubNotifier> _logger;

    public RoomHubNotifier(
        IHubContext<RoomHub> hub,
        IRoomPresence presence,
        RoomPresenceHeartbeat heartbeat,
        RoomSafety safety,
        ILogger<RoomHubNotifier> logger
    )
    {
        _hub = hub;
        _presence = presence;
        _heartbeat = heartbeat;
        _safety = safety;
        _logger = logger;
    }

    public async Task DropGuestAsync(
        string roomPublicId,
        string guestPublicId,
        CancellationToken cancellationToken = default
    )
    {
        var connections = await _presence.ListConnectionIdsAsync(
            roomPublicId,
            guestPublicId,
            cancellationToken
        );
        foreach (var connectionId in connections)
        {
            _heartbeat.Untrack(connectionId);
            await RemoveFromGroupAsync(connectionId, roomPublicId, cancellationToken);
            await _presence.LeaveConnectionAsync(connectionId, cancellationToken);
        }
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

        await DropGuestAsync(roomPublicId, profile.PublicId, cancellationToken);

        await NotifyRoomAsync(
            roomPublicId,
            profile.PublicId,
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
            await RemoveFromGroupAsync(connectionId, roomPublicId, cancellationToken);
            await _presence.LeaveConnectionAsync(connectionId, cancellationToken);
        }
    }

    public Task NotifyMessageAsync(
        string roomPublicId,
        ChatMessageView message,
        CancellationToken cancellationToken = default
    ) =>
        NotifyRoomAsync(
            roomPublicId,
            message.SenderPublicId,
            "MessageReceived",
            message,
            cancellationToken
        );

    public Task NotifyTypingAsync(
        string roomPublicId,
        TypingChanged typing,
        CancellationToken cancellationToken = default
    ) =>
        NotifyRoomAsync(
            roomPublicId,
            typing.PublicId,
            "TypingChanged",
            typing,
            cancellationToken,
            includeSender: false
        );

    public Task NotifyPresenceAsync(
        string roomPublicId,
        PresenceChanged presence,
        CancellationToken cancellationToken = default
    ) =>
        NotifyRoomAsync(
            roomPublicId,
            presence.PublicId,
            "PresenceChanged",
            presence,
            cancellationToken,
            includeSender: false
        );

    public async Task NotifyGuestAsync(
        string roomPublicId,
        string guestPublicId,
        string method,
        object payload,
        CancellationToken cancellationToken = default
    )
    {
        var connections = await _presence.ListConnectionIdsAsync(
            roomPublicId,
            guestPublicId,
            cancellationToken
        );
        foreach (var connectionId in connections)
        {
            await _hub.Clients.Client(connectionId).SendAsync(method, payload, cancellationToken);
        }
    }

    private async Task NotifyRoomAsync(
        string roomPublicId,
        string senderPublicId,
        string method,
        object payload,
        CancellationToken cancellationToken,
        bool includeSender = true
    )
    {
        var connections = await _presence.ListRoomConnectionsAsync(roomPublicId, cancellationToken);
        foreach (var connection in connections)
        {
            if (!includeSender && connection.GuestPublicId == senderPublicId)
            {
                continue;
            }

            if (
                !await _safety.CanReceivePublicAsync(
                    connection.GuestPublicId,
                    senderPublicId,
                    roomPublicId,
                    cancellationToken
                )
            )
            {
                continue;
            }

            await _hub.Clients.Client(connection.ConnectionId).SendAsync(method, payload, cancellationToken);
        }
    }

    private async Task RemoveFromGroupAsync(
        string connectionId,
        string roomPublicId,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _hub
                .Groups.RemoveFromGroupAsync(
                    connectionId,
                    RoomHub.GroupName(roomPublicId),
                    cancellationToken
                )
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

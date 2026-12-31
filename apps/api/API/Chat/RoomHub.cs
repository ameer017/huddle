using API.Guests;
using Application.Chat.Command;
using Application.Chat.Core;
using Application.Chat.Queries;
using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Chat;
using Microsoft.AspNetCore.SignalR;

namespace API.Chat;

public class RoomHub : Hub
{
    private readonly GetRoomSnapshot _snapshot;
    private readonly SendRoomMessage _send;
    private readonly SetRoomTyping _typing;
    private readonly GuestSessionLookup _sessions;
    private readonly IRoomPresence _presence;
    private readonly RoomPresenceHeartbeat _heartbeat;
    private readonly RoomHubNotifier _realtime;

    public RoomHub(
        GetRoomSnapshot snapshot,
        SendRoomMessage send,
        SetRoomTyping typing,
        GuestSessionLookup sessions,
        IRoomPresence presence,
        RoomPresenceHeartbeat heartbeat,
        RoomHubNotifier realtime
    )
    {
        _snapshot = snapshot;
        _send = send;
        _typing = typing;
        _sessions = sessions;
        _presence = presence;
        _heartbeat = heartbeat;
        _realtime = realtime;
    }

    public override async Task OnConnectedAsync()
    {
        try
        {
            await RequireGuestAsync();
        }
        catch (Exception)
        {
            Context.Abort();
            return;
        }

        _heartbeat.Track(Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _heartbeat.Untrack(Context.ConnectionId);
        await LeavePresenceAsync();
        await base.OnDisconnectedAsync(exception);
    }

    public Task<RoomSnapshot> JoinRoom(string publicId) => AssociateAsync(publicId);

    public Task<RoomSnapshot> GetSnapshot(string publicId) => AssociateAsync(publicId);

    public async Task LeaveRoom(string publicId)
    {
        await RequireGuestAsync();
        try
        {
            await _snapshot.ExecuteAsync(Token, publicId);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }

        var left = await _presence.LeaveConnectionAsync(Context.ConnectionId);
        var roomPublicId = left?.RoomPublicId ?? publicId;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(roomPublicId));
        if (left is { LastConnection: true })
        {
            await _realtime.NotifyPresenceAsync(
                left.RoomPublicId,
                new PresenceChanged(
                    left.Guest.PublicId,
                    left.Guest.Nickname,
                    left.Guest.AvatarId,
                    "left"
                )
            );
        }
    }

    public async Task<ChatMessageView> SendMessage(string publicId, string body)
    {
        await RequireGuestAsync();
        ChatMessageView message;
        try
        {
            message = await _send.ExecuteAsync(Token, publicId, body);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }

        // Stay in the room group without rebuilding the full snapshot on every send.
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(publicId));
        await _realtime.NotifyMessageAsync(publicId, message);
        return message;
    }

    public Task StartTyping(string publicId) => SetTypingAsync(publicId, typing: true);

    public Task StopTyping(string publicId) => SetTypingAsync(publicId, typing: false);

    public static string GroupName(string publicId) => $"room:{publicId}";

    private async Task<RoomSnapshot> AssociateAsync(string publicId)
    {
        var guest = await RequireGuestAsync();
        RoomSnapshot snapshot;
        try
        {
            snapshot = await _snapshot.ExecuteAsync(Token, publicId);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }

        var previous = await _presence.LeaveConnectionAsync(Context.ConnectionId);
        if (previous is not null && previous.RoomPublicId != snapshot.Room.PublicId)
        {
            await Groups.RemoveFromGroupAsync(
                Context.ConnectionId,
                GroupName(previous.RoomPublicId)
            );
            if (previous.LastConnection)
            {
                await _realtime.NotifyPresenceAsync(
                    previous.RoomPublicId,
                    new PresenceChanged(
                        previous.Guest.PublicId,
                        previous.Guest.Nickname,
                        previous.Guest.AvatarId,
                        "left"
                    )
                );
            }
        }

        var alreadyPresent = snapshot.Presence.Any(person => person.PublicId == guest.PublicId);
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(snapshot.Room.PublicId));
        await _presence.JoinAsync(
            Context.ConnectionId,
            snapshot.Room.PublicId,
            new PresenceGuest(guest.PublicId, guest.Nickname!, guest.AvatarId!)
        );

        if (!alreadyPresent)
        {
            await _realtime.NotifyPresenceAsync(
                snapshot.Room.PublicId,
                new PresenceChanged(guest.PublicId, guest.Nickname!, guest.AvatarId!, "joined")
            );
        }

        try
        {
            return await _snapshot.ExecuteAsync(Token, publicId);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }
    }

    private async Task SetTypingAsync(string publicId, bool typing)
    {
        var snapshot = await AssociateAsync(publicId);
        PresenceGuest guest;
        try
        {
            guest = await _typing.ExecuteAsync(Token, snapshot.Room.PublicId, typing);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }

        await _realtime.NotifyTypingAsync(
            snapshot.Room.PublicId,
            new TypingChanged(guest.PublicId, guest.Nickname, guest.AvatarId, typing)
        );
    }

    private async Task LeavePresenceAsync()
    {
        var left = await _presence.LeaveConnectionAsync(Context.ConnectionId);
        if (left is null)
        {
            return;
        }

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(left.RoomPublicId));
        if (!left.LastConnection)
        {
            return;
        }

        await _realtime.NotifyPresenceAsync(
            left.RoomPublicId,
            new PresenceChanged(
                left.Guest.PublicId,
                left.Guest.Nickname,
                left.Guest.AvatarId,
                "left"
            )
        );
    }

    private async Task<Domain.Guests.GuestSession> RequireGuestAsync()
    {
        try
        {
            return await _sessions.RequireOnboardedAsync(Token);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }
    }

    private string? Token =>
        Context.GetHttpContext() is { } httpContext
            ? GuestSessionCookie.Read(httpContext.Request)
            : null;

    private static HubException ToHubException(Exception exception) =>
        exception switch
        {
            HubException hubException => hubException,
            GuestSessionInactiveException => new HubException("Guest session is not active."),
            GuestAgeNotAttestedException => new HubException("Age attestation is required."),
            GuestOnboardingRequiredException => new HubException("Onboarding is required."),
            RoomNotFoundException => new HubException("Room was not found."),
            RoomAccessDeniedException => new HubException("Room access is denied."),
            RoomNotJoinableException => new HubException("Room is not available."),
            RoomMutedException => new HubException("You are muted in this room."),
            RoomBannedException => new HubException("You cannot join this room."),
            ModerationTargetNotFoundException => new HubException("Participant was not found."),
            InvalidOperationException invalidOperation => new HubException(invalidOperation.Message),
            ArgumentException argumentException => new HubException(
                PublicValidationTitle(argumentException)
            ),
            _ => new HubException("The room request failed."),
        };

    private static string PublicValidationTitle(ArgumentException exception)
    {
        var message = exception.Message;
        if (string.IsNullOrEmpty(exception.ParamName))
        {
            return message;
        }

        var suffix = $" (Parameter '{exception.ParamName}')";
        return message.EndsWith(suffix, StringComparison.Ordinal)
            ? message[..^suffix.Length]
            : message;
    }
}

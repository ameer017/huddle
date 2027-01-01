using API.Guests;
using Application.Chat.Command;
using Application.Chat.Core;
using Application.Chat.Queries;
using Application.Guests.Core;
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

    public RoomHub(
        GetRoomSnapshot snapshot,
        SendRoomMessage send,
        SetRoomTyping typing,
        GuestSessionLookup sessions,
        IRoomPresence presence,
        RoomPresenceHeartbeat heartbeat
    )
    {
        _snapshot = snapshot;
        _send = send;
        _typing = typing;
        _sessions = sessions;
        _presence = presence;
        _heartbeat = heartbeat;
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
        var guest = await RequireGuestAsync();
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
        await LeaveGroupsAsync(roomPublicId, guest.PublicId);
        if (left is { LastConnection: true })
        {
            await Clients
                .Group(GroupName(left.RoomPublicId))
                .SendAsync(
                    "PresenceChanged",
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
        SentMessage sent;
        try
        {
            sent = await _send.ExecuteAsync(Token, publicId, body);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }

        // Stay in the room group without rebuilding the full snapshot on every send.
        await JoinGroupsAsync(publicId, sent.Message.SenderPublicId);
        await Clients
            .Groups(GuestGroupNames(publicId, sent.RecipientPublicIds))
            .SendAsync("MessageReceived", sent.Message);
        return sent.Message;
    }

    public Task StartTyping(string publicId) => SetTypingAsync(publicId, typing: true);

    public Task StopTyping(string publicId) => SetTypingAsync(publicId, typing: false);

    public static string GroupName(string publicId) => $"room:{publicId}";

    // One group per guest in a room, so chat can skip guests who blocked or muted the sender.
    public static string GuestGroupName(string publicId, string guestPublicId) =>
        $"{GroupName(publicId)}:{guestPublicId}";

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
            await LeaveGroupsAsync(previous.RoomPublicId, previous.Guest.PublicId);
            if (previous.LastConnection)
            {
                await Clients
                    .Group(GroupName(previous.RoomPublicId))
                    .SendAsync(
                        "PresenceChanged",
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
        await JoinGroupsAsync(snapshot.Room.PublicId, guest.PublicId);
        await _presence.JoinAsync(
            Context.ConnectionId,
            snapshot.Room.PublicId,
            new PresenceGuest(guest.PublicId, guest.Nickname!, guest.AvatarId!)
        );

        if (!alreadyPresent)
        {
            await Clients
                .OthersInGroup(GroupName(snapshot.Room.PublicId))
                .SendAsync(
                    "PresenceChanged",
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
        SentTyping sent;
        try
        {
            sent = await _typing.ExecuteAsync(Token, snapshot.Room.PublicId, typing);
        }
        catch (Exception exception)
        {
            throw ToHubException(exception);
        }

        var guest = sent.Guest;
        var change = new TypingChanged(guest.PublicId, guest.Nickname, guest.AvatarId, typing);
        var others = sent.RecipientPublicIds.Where(id => id != guest.PublicId);
        await Clients
            .Groups(GuestGroupNames(snapshot.Room.PublicId, others))
            .SendAsync("TypingChanged", change);
        await Clients
            .OthersInGroup(GuestGroupName(snapshot.Room.PublicId, guest.PublicId))
            .SendAsync("TypingChanged", change);
    }

    private async Task JoinGroupsAsync(string publicId, string guestPublicId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(publicId));
        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            GuestGroupName(publicId, guestPublicId)
        );
    }

    private async Task LeaveGroupsAsync(string publicId, string guestPublicId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(publicId));
        await Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            GuestGroupName(publicId, guestPublicId)
        );
    }

    private static IReadOnlyList<string> GuestGroupNames(
        string publicId,
        IEnumerable<string> guestPublicIds
    ) => guestPublicIds.Select(id => GuestGroupName(publicId, id)).ToList();

    private async Task LeavePresenceAsync()
    {
        var left = await _presence.LeaveConnectionAsync(Context.ConnectionId);
        if (left is null)
        {
            return;
        }

        await LeaveGroupsAsync(left.RoomPublicId, left.Guest.PublicId);
        if (!left.LastConnection)
        {
            return;
        }

        await Clients
            .Group(GroupName(left.RoomPublicId))
            .SendAsync(
                "PresenceChanged",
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

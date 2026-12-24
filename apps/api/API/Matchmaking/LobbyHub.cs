using API.Guests;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Domain.Matchmaking;
using Microsoft.AspNetCore.SignalR;

namespace API.Matchmaking;

public class LobbyHub : Hub
{
    private readonly GuestSessionLookup _sessions;
    private readonly IMatchLobbyPresence _lobby;
    private readonly MatchmakingSettings _settings;

    public LobbyHub(
        GuestSessionLookup sessions,
        IMatchLobbyPresence lobby,
        MatchmakingSettings settings
    )
    {
        _sessions = sessions;
        _lobby = lobby;
        _settings = settings;
    }

    public override async Task OnConnectedAsync()
    {
        GuestSessionProfile guest;
        try
        {
            guest = await RequireGuestAsync();
        }
        catch (Exception)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(guest.Id));
        await _lobby.JoinAsync(Context.ConnectionId, guest.Id);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var left = await _lobby.LeaveAsync(Context.ConnectionId);
        if (left is { LastConnection: true })
        {
            await _lobby.StartGraceAsync(left.GuestSessionId, _settings.DisconnectGrace);
        }

        await base.OnDisconnectedAsync(exception);
    }

    public static string GroupName(Guid guestSessionId) => $"guest:{guestSessionId:D}";

    private async Task<GuestSessionProfile> RequireGuestAsync()
    {
        var guest = await _sessions.RequireOnboardedAsync(Token);
        return new GuestSessionProfile(guest.Id);
    }

    private string? Token =>
        Context.GetHttpContext() is { } httpContext
            ? GuestSessionCookie.Read(httpContext.Request)
            : null;

    private sealed record GuestSessionProfile(Guid Id);
}

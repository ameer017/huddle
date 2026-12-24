using Application.Matchmaking.Core;
using Microsoft.AspNetCore.SignalR;

namespace API.Matchmaking;

public sealed class LobbyHubNotifier : IMatchNotifier
{
    private readonly IHubContext<LobbyHub> _hub;

    public LobbyHubNotifier(IHubContext<LobbyHub> hub)
    {
        _hub = hub;
    }

    public async Task NotifyMatchFoundAsync(
        IReadOnlyList<Guid> guestSessionIds,
        MatchTicketView ticket,
        CancellationToken cancellationToken = default
    )
    {
        foreach (var guestSessionId in guestSessionIds)
        {
            await _hub
                .Clients.Group(LobbyHub.GroupName(guestSessionId))
                .SendAsync("MatchFound", ticket, cancellationToken);
        }
    }

    public async Task NotifyTicketChangedAsync(
        Guid guestSessionId,
        MatchTicketView? ticket,
        CancellationToken cancellationToken = default
    )
    {
        await _hub
            .Clients.Group(LobbyHub.GroupName(guestSessionId))
            .SendAsync("TicketChanged", ticket, cancellationToken);
    }
}

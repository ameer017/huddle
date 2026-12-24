using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Matchmaking.Core;

public sealed class AcceptMatch
{
    private readonly IMatchmakingStore _tickets;
    private readonly IMatchLobbyPresence _lobby;
    private readonly MatchmakingSettings _settings;

    public AcceptMatch(
        IMatchmakingStore tickets,
        IMatchLobbyPresence lobby,
        MatchmakingSettings settings
    )
    {
        _tickets = tickets;
        _lobby = lobby;
        _settings = settings;
    }

    public async Task ForGuestAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var ticket = await _tickets.GetOpenByGuestAsync(guestSessionId, cancellationToken);
        if (ticket?.Status == MatchmakingTicketStatus.Matched)
        {
            await MarkAsync(ticket, cancellationToken);
        }
    }

    public async Task ForRoomAsync(
        Guid guestSessionId,
        Room room,
        CancellationToken cancellationToken = default
    )
    {
        if (!room.IsMatched)
        {
            return;
        }

        var ticket = await _tickets.GetOpenByGuestAsync(guestSessionId, cancellationToken);
        if (ticket?.Status == MatchmakingTicketStatus.Matched && ticket.RoomId == room.Id)
        {
            await MarkAsync(ticket, cancellationToken);
        }
    }

    public Task MarkAsync(MatchmakingTicket ticket, CancellationToken cancellationToken = default) =>
        _lobby.MarkSeenAsync(
            ticket.Id,
            _settings.AcceptWindow + TimeSpan.FromMinutes(1),
            cancellationToken
        );
}

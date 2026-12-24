using Application.Guests.Core;
using Application.Matchmaking.Core;
using Domain.Matchmaking;

namespace Application.Matchmaking.Queries;

public sealed class GetCurrentTicket
{
    private readonly IMatchmakingStore _tickets;
    private readonly IMatchLobbyPresence _lobby;
    private readonly GuestSessionLookup _sessions;
    private readonly MatchTicketReader _reader;
    private readonly AcceptMatch _accept;
    private readonly MatchmakingSettings _settings;

    public GetCurrentTicket(
        IMatchmakingStore tickets,
        IMatchLobbyPresence lobby,
        GuestSessionLookup sessions,
        MatchTicketReader reader,
        AcceptMatch accept,
        MatchmakingSettings settings
    )
    {
        _tickets = tickets;
        _lobby = lobby;
        _sessions = sessions;
        _reader = reader;
        _accept = accept;
        _settings = settings;
    }

    public async Task<MatchTicketView> ExecuteAsync(
        string? rawToken,
        CancellationToken cancellationToken = default
    )
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var ticket = await _tickets.GetOpenByGuestAsync(guest.Id, cancellationToken);
        if (ticket is null)
        {
            throw new MatchTicketNotFoundException();
        }

        if (ticket.IsQueued
            && !await _lobby.HasConnectionAsync(guest.Id, cancellationToken)
            && !await _lobby.HasUsedLobbyAsync(guest.Id, cancellationToken))
        {
            await _lobby.TouchRestAsync(guest.Id, _settings.DisconnectGrace, cancellationToken);
        }

        if (ticket.Status == MatchmakingTicketStatus.Matched)
        {
            await _accept.MarkAsync(ticket, cancellationToken);
        }

        return await _reader.ToViewAsync(ticket, cancellationToken);
    }
}

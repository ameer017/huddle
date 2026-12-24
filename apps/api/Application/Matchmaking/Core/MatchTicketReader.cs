using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Matchmaking.Core;

public sealed class MatchTicketReader
{
    private readonly IMatchmakingStore _tickets;
    private readonly IActivityStore _activities;
    private readonly IRoomStore _rooms;

    public MatchTicketReader(IMatchmakingStore tickets, IActivityStore activities, IRoomStore rooms)
    {
        _tickets = tickets;
        _activities = activities;
        _rooms = rooms;
    }

    public async Task<MatchTicketView> ToViewAsync(
        MatchmakingTicket ticket,
        CancellationToken cancellationToken = default
    )
    {
        var activity = await _activities.GetByIdAsync(ticket.ActivityId, cancellationToken);
        if (activity is null)
        {
            throw new InvalidOperationException("Activity is not available.");
        }

        var preferences = await _tickets.ListPreferencesAsync(ticket.Id, cancellationToken);
        Room? room = null;
        if (ticket.RoomId is Guid roomId)
        {
            room = await _rooms.GetByIdAsync(roomId, cancellationToken);
        }

        return MatchTicketMapper.ToView(ticket, activity, preferences, room);
    }
}

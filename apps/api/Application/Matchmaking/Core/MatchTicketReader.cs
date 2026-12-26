using Domain.Guests;
using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Matchmaking.Core;

public sealed class MatchTicketReader
{
    private readonly IMatchmakingStore _tickets;
    private readonly IActivityStore _activities;
    private readonly IRoomStore _rooms;
    private readonly IGuestSessionStore _guests;

    public MatchTicketReader(
        IMatchmakingStore tickets,
        IActivityStore activities,
        IRoomStore rooms,
        IGuestSessionStore guests
    )
    {
        _tickets = tickets;
        _activities = activities;
        _rooms = rooms;
        _guests = guests;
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

        var waiting = ticket.IsQueued
            ? await ListWaitingAsync(ticket, activity.Slug, cancellationToken)
            : [];

        return MatchTicketMapper.ToView(ticket, activity, preferences, room, waiting);
    }

    private async Task<IReadOnlyList<MatchWaitingGuestView>> ListWaitingAsync(
        MatchmakingTicket ticket,
        string activitySlug,
        CancellationToken cancellationToken
    )
    {
        var queueKey = MatchQueueKey.For(ticket, activitySlug);
        var queued = await _tickets.ListQueuedAsync(cancellationToken);
        var waiting = new List<MatchWaitingGuestView>();
        foreach (var other in queued.OrderBy(item => item.CreatedAt))
        {
            if (
                other.ActivityId != ticket.ActivityId
                || MatchQueueKey.For(other, activitySlug) != queueKey
            )
            {
                continue;
            }

            var guest = await _guests.GetByIdAsync(other.GuestSessionId, cancellationToken);
            if (
                guest is null
                || string.IsNullOrWhiteSpace(guest.Nickname)
                || string.IsNullOrWhiteSpace(guest.AvatarId)
            )
            {
                continue;
            }

            waiting.Add(new MatchWaitingGuestView(guest.PublicId, guest.Nickname, guest.AvatarId));
        }

        return waiting;
    }
}

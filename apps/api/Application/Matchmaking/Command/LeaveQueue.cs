using Application.Guests.Core;
using Application.Matchmaking.Core;
using Domain.Matchmaking;

namespace Application.Matchmaking.Command;

public sealed class LeaveQueue
{
    private readonly IMatchmakingStore _tickets;
    private readonly IActivityStore _activities;
    private readonly IMatchQueue _queue;
    private readonly GuestSessionLookup _sessions;
    private readonly IMatchNotifier _notifier;

    public LeaveQueue(
        IMatchmakingStore tickets,
        IActivityStore activities,
        IMatchQueue queue,
        GuestSessionLookup sessions,
        IMatchNotifier notifier
    )
    {
        _tickets = tickets;
        _activities = activities;
        _queue = queue;
        _sessions = sessions;
        _notifier = notifier;
    }

    public async Task ExecuteAsync(string? rawToken, CancellationToken cancellationToken = default)
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var ticket = await _tickets.GetOpenByGuestAsync(guest.Id, cancellationToken);
        if (ticket is null)
        {
            throw new MatchTicketNotFoundException();
        }

        if (!ticket.IsQueued)
        {
            throw new MatchTicketConflictException("Leave the matched room instead of the queue.");
        }

        ticket.Cancel();
        await _tickets.SaveChangesAsync(cancellationToken);

        var activity = await _activities.GetByIdAsync(ticket.ActivityId, cancellationToken);
        if (activity is not null)
        {
            await _queue.RemoveAsync(
                new MatchQueueEntry(
                    ticket.Id,
                    ticket.GuestSessionId,
                    MatchQueueKey.For(ticket, activity.Slug),
                    ticket.CreatedAt,
                    ticket.ExpiresAt
                ),
                cancellationToken
            );
        }

        await _notifier.NotifyTicketChangedAsync(guest.Id, null, cancellationToken);
    }
}

using Application.Matchmaking.Core;
using Domain.Matchmaking;

namespace Application.Matchmaking.Command;

public sealed class CleanupMatchmaking
{
    private readonly IMatchmakingStore _tickets;
    private readonly IActivityStore _activities;
    private readonly IMatchQueue _queue;
    private readonly IMatchLobbyPresence _lobby;
    private readonly DeclineMatch _decline;
    private readonly IMatchNotifier _notifier;
    private readonly MatchmakingSettings _settings;
    private readonly TimeProvider _clock;

    public CleanupMatchmaking(
        IMatchmakingStore tickets,
        IActivityStore activities,
        IMatchQueue queue,
        IMatchLobbyPresence lobby,
        DeclineMatch decline,
        IMatchNotifier notifier,
        MatchmakingSettings settings,
        TimeProvider clock
    )
    {
        _tickets = tickets;
        _activities = activities;
        _queue = queue;
        _lobby = lobby;
        _decline = decline;
        _notifier = notifier;
        _settings = settings;
        _clock = clock;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow();
        await ExpireQueuedAsync(now, cancellationToken);
        await RehydrateAsync(now, cancellationToken);
        await ExpireDisconnectedAsync(now, cancellationToken);
        await ExpireRestQueuedAsync(cancellationToken);
        await DeclineUnseenMatchesAsync(now, cancellationToken);
    }

    private async Task ExpireQueuedAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var queued = await _tickets.ListQueuedAsync(cancellationToken);
        foreach (var ticket in queued.Where(ticket => ticket.HasExpired(now)))
        {
            ticket.Expire(now);
            await RemoveFromQueueAsync(ticket, cancellationToken);
            await _notifier.NotifyTicketChangedAsync(
                ticket.GuestSessionId,
                null,
                cancellationToken
            );
        }

        await _tickets.SaveChangesAsync(cancellationToken);
    }

    private async Task RehydrateAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var queued = await _tickets.ListQueuedAsync(cancellationToken);
        foreach (var ticket in queued.Where(ticket => !ticket.HasExpired(now)))
        {
            var redisId = await _queue.GetGuestTicketIdAsync(
                ticket.GuestSessionId,
                cancellationToken
            );
            if (redisId == ticket.Id)
            {
                continue;
            }

            var activity = await _activities.GetByIdAsync(ticket.ActivityId, cancellationToken);
            if (activity is null)
            {
                continue;
            }

            await _queue.EnqueueAsync(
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
    }

    private async Task ExpireDisconnectedAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var expiredGrace = await _lobby.ListGraceGuestsAsync(cancellationToken);
        foreach (var guestSessionId in expiredGrace)
        {
            if (await _lobby.HasConnectionAsync(guestSessionId, cancellationToken))
            {
                await _lobby.ClearGraceAsync(guestSessionId, cancellationToken);
                continue;
            }

            var ticket = await _tickets.GetOpenByGuestAsync(guestSessionId, cancellationToken);
            if (ticket is null || !ticket.IsQueued)
            {
                await _lobby.ClearGraceAsync(guestSessionId, cancellationToken);
                continue;
            }

            ticket.Abandon();

            await RemoveFromQueueAsync(ticket, cancellationToken);
            await _lobby.ClearGraceAsync(guestSessionId, cancellationToken);
            await _notifier.NotifyTicketChangedAsync(guestSessionId, null, cancellationToken);
        }

        await _tickets.SaveChangesAsync(cancellationToken);
    }

    private async Task ExpireRestQueuedAsync(CancellationToken cancellationToken)
    {
        var queued = await _tickets.ListQueuedAsync(cancellationToken);
        foreach (var ticket in queued)
        {
            if (
                await _lobby.HasConnectionAsync(ticket.GuestSessionId, cancellationToken)
                || await _lobby.HasUsedLobbyAsync(ticket.GuestSessionId, cancellationToken)
                || await _lobby.HasRestPresenceAsync(ticket.GuestSessionId, cancellationToken)
            )
            {
                continue;
            }

            ticket.Abandon();
            await RemoveFromQueueAsync(ticket, cancellationToken);
            await _notifier.NotifyTicketChangedAsync(
                ticket.GuestSessionId,
                null,
                cancellationToken
            );
        }

        await _tickets.SaveChangesAsync(cancellationToken);
    }

    private async Task DeclineUnseenMatchesAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var matched = await _tickets.ListMatchedAsync(cancellationToken);
        foreach (var ticket in matched)
        {
            if (ticket.MatchedAt is null || now < ticket.MatchedAt + _settings.AcceptWindow)
            {
                continue;
            }

            if (await _lobby.HasSeenAsync(ticket.Id, cancellationToken))
            {
                continue;
            }

            if (await _lobby.HasConnectionAsync(ticket.GuestSessionId, cancellationToken))
            {
                continue;
            }

            await _decline.DeclineTicketAsync(ticket, cancellationToken);
            await _notifier.NotifyTicketChangedAsync(
                ticket.GuestSessionId,
                null,
                cancellationToken
            );
        }
    }

    private async Task RemoveFromQueueAsync(
        MatchmakingTicket ticket,
        CancellationToken cancellationToken
    )
    {
        var activity = await _activities.GetByIdAsync(ticket.ActivityId, cancellationToken);
        if (activity is null)
        {
            return;
        }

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
}

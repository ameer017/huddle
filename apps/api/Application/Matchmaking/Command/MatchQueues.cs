using Application.Activities.Command;
using Application.Matchmaking.Core;
using Application.Rooms.Core;
using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Matchmaking.Command;

public sealed class MatchQueues
{
    private readonly IMatchQueue _queue;
    private readonly IMatchmakingStore _tickets;
    private readonly IActivityStore _activities;
    private readonly IRoomStore _rooms;
    private readonly IRoomTokenService _roomTokens;
    private readonly MatchTicketReader _reader;
    private readonly IMatchNotifier _notifier;
    private readonly IMatchLobbyPresence _lobby;
    private readonly AcceptMatch _accept;
    private readonly EnsurePendingActivity _pending;
    private readonly MatchmakingSettings _settings;
    private readonly TimeProvider _clock;

    public MatchQueues(
        IMatchQueue queue,
        IMatchmakingStore tickets,
        IActivityStore activities,
        IRoomStore rooms,
        IRoomTokenService roomTokens,
        MatchTicketReader reader,
        IMatchNotifier notifier,
        IMatchLobbyPresence lobby,
        AcceptMatch accept,
        EnsurePendingActivity pending,
        MatchmakingSettings settings,
        TimeProvider clock
    )
    {
        _queue = queue;
        _tickets = tickets;
        _activities = activities;
        _rooms = rooms;
        _roomTokens = roomTokens;
        _reader = reader;
        _notifier = notifier;
        _lobby = lobby;
        _accept = accept;
        _pending = pending;
        _settings = settings;
        _clock = clock;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var keys = await _queue.ListQueueKeysAsync(cancellationToken);
        foreach (var key in keys)
        {
            await MatchQueueAsync(key, cancellationToken);
        }
    }

    private async Task MatchQueueAsync(string queueKey, CancellationToken cancellationToken)
    {
        await using var held = await _queue.TryLockAsync(
            queueKey,
            _settings.LockTtl,
            cancellationToken
        );
        if (held is null)
        {
            return;
        }

        while (await TryMatchOnceAsync(queueKey, cancellationToken))
        {
        }
    }

    private async Task<bool> TryMatchOnceAsync(string queueKey, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var entries = await _queue.ListAsync(queueKey, cancellationToken);
        var ready = new List<(MatchQueueEntry Entry, MatchmakingTicket Ticket, Activity Activity)>();

        foreach (var entry in entries)
        {
            var ticket = await _tickets.GetByIdAsync(entry.TicketId, cancellationToken);
            if (ticket is null || !ticket.IsQueued || ticket.HasExpired(now))
            {
                await _queue.RemoveAsync(entry, cancellationToken);
                continue;
            }

            var activity = await _activities.GetByIdAsync(ticket.ActivityId, cancellationToken);
            if (activity is null || !activity.Enabled)
            {
                await _queue.RemoveAsync(entry, cancellationToken);
                continue;
            }

            ready.Add((entry, ticket, activity));
        }

        if (ready.Count == 0)
        {
            return false;
        }

        var sample = ready[0];
        var groupSize = SelectGroupSize(ready, sample.Ticket, sample.Activity, now);
        if (groupSize is null)
        {
            return false;
        }

        var group = ready.Take(groupSize.Value).ToList();
        Room? room = null;
        var matched = false;
        var live = new List<(MatchQueueEntry Entry, MatchmakingTicket Ticket)>();
        await _tickets.ExecuteInTransactionAsync(
            async ct =>
            {
                room = null;
                matched = false;
                live.Clear();
                foreach (var item in group)
                {
                    var ticket = await _tickets.GetByIdAsync(item.Ticket.Id, ct);
                    if (ticket is null || !ticket.IsQueued || ticket.HasExpired(now))
                    {
                        return;
                    }

                    live.Add((item.Entry, ticket));
                }

                room = Room.CreateMatched(
                    now,
                    Guid.NewGuid(),
                    _roomTokens.CreatePublicId(),
                    sample.Activity.Id,
                    sample.Activity.Name,
                    live.Count
                );
                await _rooms.AddRoomAsync(room, ct);
                foreach (var item in live)
                {
                    item.Ticket.Match(now, room.Id);
                    await _rooms.AddParticipantAsync(
                        new RoomParticipant(
                            now,
                            Guid.NewGuid(),
                            room.Id,
                            item.Ticket.GuestSessionId,
                            RoomRole.Member
                        ),
                        ct
                    );
                }

                await _rooms.SaveChangesAsync(ct);
                await _tickets.SaveChangesAsync(ct);
                await _pending.ExecuteAsync(room, sample.Activity.Id, ct);
                await _rooms.SaveChangesAsync(ct);
                matched = true;
            },
            cancellationToken
        );

        if (!matched || room is null)
        {
            return false;
        }

        foreach (var item in live)
        {
            await _queue.RemoveAsync(item.Entry, cancellationToken);
            if (await _lobby.HasConnectionAsync(item.Ticket.GuestSessionId, cancellationToken))
            {
                await _accept.ForGuestAsync(item.Ticket.GuestSessionId, cancellationToken);
            }

            var view = await _reader.ToViewAsync(item.Ticket, cancellationToken);
            await _notifier.NotifyMatchFoundAsync(
                [item.Ticket.GuestSessionId],
                view,
                cancellationToken
            );
        }

        return true;
    }

    private int? SelectGroupSize(
        IReadOnlyList<(MatchQueueEntry Entry, MatchmakingTicket Ticket, Activity Activity)> ready,
        MatchmakingTicket sample,
        Activity activity,
        DateTimeOffset now
    )
    {
        if (sample.Mode == MatchmakingMode.Custom)
        {
            var preferred = sample.PreferredGroupSize ?? activity.MinPlayers;
            if (ready.Count >= preferred)
            {
                return preferred;
            }

            var waited = now - ready[0].Ticket.CreatedAt >= _settings.SmallerGroupWait;
            return waited && ready.Count >= activity.MinPlayers
                ? Math.Min(ready.Count, preferred)
                : null;
        }

        if (ready.Count >= activity.MaxPlayers)
        {
            return activity.MaxPlayers;
        }

        var quickWaited = now - ready[0].Ticket.CreatedAt >= _settings.SmallerGroupWait;
        if (quickWaited && ready.Count >= activity.MinPlayers)
        {
            return Math.Min(ready.Count, activity.MaxPlayers);
        }

        return null;
    }
}

using Application.Activities.Command;
using Application.Activities.Core;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Matchmaking.Command;

public sealed class DeclineMatch
{
    private readonly IMatchmakingStore _tickets;
    private readonly IRoomStore _rooms;
    private readonly IActivityStore _activities;
    private readonly GuestSessionLookup _sessions;
    private readonly IMatchNotifier _notifier;
    private readonly AbandonActivity _abandon;
    private readonly TimeProvider _clock;

    public DeclineMatch(
        IMatchmakingStore tickets,
        IRoomStore rooms,
        IActivityStore activities,
        GuestSessionLookup sessions,
        IMatchNotifier notifier,
        AbandonActivity abandon,
        TimeProvider clock
    )
    {
        _tickets = tickets;
        _rooms = rooms;
        _activities = activities;
        _sessions = sessions;
        _notifier = notifier;
        _abandon = abandon;
        _clock = clock;
    }

    public async Task ExecuteAsync(string? rawToken, CancellationToken cancellationToken = default)
    {
        var guest = await _sessions.RequireOnboardedAsync(rawToken, cancellationToken);
        var ticket = await _tickets.GetOpenByGuestAsync(guest.Id, cancellationToken);
        if (ticket is null || ticket.Status != MatchmakingTicketStatus.Matched)
        {
            throw new MatchTicketNotFoundException();
        }

        await DeclineTicketAsync(ticket, cancellationToken);
        await _notifier.NotifyTicketChangedAsync(guest.Id, null, cancellationToken);
    }

    public async Task DeclineTicketAsync(
        MatchmakingTicket ticket,
        CancellationToken cancellationToken = default
    )
    {
        var now = _clock.GetUtcNow();
        var released = new List<Guid>();
        if (ticket.RoomId is Guid lockedRoomId)
        {
            await using (await ActivityRoomGate.AcquireAsync(lockedRoomId, cancellationToken))
            {
                await DeclineInTransactionAsync(ticket, now, released, cancellationToken);
            }
        }
        else
        {
            await DeclineInTransactionAsync(ticket, now, released, cancellationToken);
        }

        foreach (var guestSessionId in released)
        {
            await _notifier.NotifyTicketChangedAsync(guestSessionId, null, cancellationToken);
        }
    }

    private async Task DeclineInTransactionAsync(
        MatchmakingTicket ticket,
        DateTimeOffset now,
        List<Guid> released,
        CancellationToken cancellationToken
    )
    {
        await _tickets.ExecuteInTransactionAsync(
            async ct =>
            {
                released.Clear();
                ticket.Decline();
                if (ticket.RoomId is Guid roomId)
                {
                    var membership = await _rooms.GetActiveParticipantAsync(
                        roomId,
                        ticket.GuestSessionId,
                        ct
                    );
                    membership?.Leave(now);
                    await _rooms.SaveChangesAsync(ct);
                    await _abandon.SyncMembershipAsync(roomId, ticket.GuestSessionId, ct);

                    var remaining = await _rooms.CountActiveParticipantsAsync(roomId, ct);
                    var room = await _rooms.GetByIdAsync(roomId, ct);
                    var activity = await _activities.GetByIdAsync(ticket.ActivityId, ct);
                    var minimum = activity?.MinPlayers ?? 2;
                    if (room is not null && remaining < minimum)
                    {
                        room.Close(now);
                        var others = (await _tickets.ListMatchedAsync(ct))
                            .Where(other => other.RoomId == roomId && other.Id != ticket.Id)
                            .ToList();
                        foreach (var other in others)
                        {
                            other.Decline();
                            var otherMembership = await _rooms.GetActiveParticipantAsync(
                                roomId,
                                other.GuestSessionId,
                                ct
                            );
                            otherMembership?.Leave(now);
                            released.Add(other.GuestSessionId);
                        }
                    }
                }

                await _tickets.SaveChangesAsync(ct);
                await _rooms.SaveChangesAsync(ct);
            },
            cancellationToken
        );
    }
}

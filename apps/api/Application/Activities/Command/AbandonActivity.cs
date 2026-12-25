using Domain.Activities;
using Domain.Rooms;

namespace Application.Activities.Command;

public sealed class AbandonActivity
{
    private readonly IActivitySessionStore _sessions;
    private readonly IRoomStore _rooms;
    private readonly TimeProvider _clock;

    public AbandonActivity(IActivitySessionStore sessions, IRoomStore rooms, TimeProvider clock)
    {
        _sessions = sessions;
        _rooms = rooms;
        _clock = clock;
    }

    public async Task ForRoomAsync(Guid roomId, CancellationToken cancellationToken = default)
    {
        var session = await _sessions.GetOpenByRoomIdAsync(roomId, cancellationToken);
        if (session is null)
        {
            return;
        }

        session.Abandon(_clock.GetUtcNow());
        await _sessions.SaveChangesAsync(cancellationToken);
    }

    public async Task SyncMembershipAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var session = await _sessions.GetOpenByRoomIdAsync(roomId, cancellationToken);
        if (session is null)
        {
            return;
        }

        var now = _clock.GetUtcNow();
        var participants = await _sessions.ListParticipantsAsync(session.Id, cancellationToken);
        var leaving = participants.FirstOrDefault(player =>
            player.GuestSessionId == guestSessionId && player.IsActive
        );
        leaving?.Leave(now);

        var remaining = participants.Count(player => player.IsActive);
        var room = await _rooms.GetByIdAsync(roomId, cancellationToken);
        if (room is null || remaining < 2 || !room.IsActive(now))
        {
            session.Abandon(now);
        }

        await _sessions.SaveChangesAsync(cancellationToken);
    }
}

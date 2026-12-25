using Application.Activities.Core;
using Domain.Activities;
using Domain.Rooms;

namespace Application.Activities.Command;

public sealed class CleanupActivities
{
    private readonly IActivitySessionStore _sessions;
    private readonly IRoomStore _rooms;
    private readonly TimeProvider _clock;

    public CleanupActivities(IActivitySessionStore sessions, IRoomStore rooms, TimeProvider clock)
    {
        _sessions = sessions;
        _rooms = rooms;
        _clock = clock;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var live = await _sessions.ListLiveAsync(cancellationToken);
        foreach (var session in live)
        {
            await using (await ActivityRoomGate.AcquireAsync(session.RoomId, cancellationToken))
            {
                await _sessions.ExecuteInTransactionAsync(
                    async ct =>
                    {
                        var current = await _sessions.GetByRoomIdAsync(session.RoomId, ct);
                        if (current is null || current.Id != session.Id || !current.IsLive)
                        {
                            return;
                        }

                        var now = _clock.GetUtcNow();
                        var room = await _rooms.GetByIdAsync(session.RoomId, ct);
                        if (room is null || !room.IsActive(now))
                        {
                            current.Abandon(now);
                            await _sessions.SaveChangesAsync(ct);
                        }
                    },
                    cancellationToken
                );
            }
        }
    }
}

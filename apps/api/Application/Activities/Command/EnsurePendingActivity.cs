using Domain.Activities;
using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Activities.Command;

public sealed class EnsurePendingActivity
{
    private readonly IActivitySessionStore _sessions;
    private readonly IActivityStore _activities;
    private readonly IRoomStore _rooms;
    private readonly TimeProvider _clock;

    public EnsurePendingActivity(
        IActivitySessionStore sessions,
        IActivityStore activities,
        IRoomStore rooms,
        TimeProvider clock
    )
    {
        _sessions = sessions;
        _activities = activities;
        _rooms = rooms;
        _clock = clock;
    }

    public async Task ExecuteAsync(
        Room room,
        Guid activityId,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await _sessions.GetOpenByRoomIdAsync(room.Id, cancellationToken);
        if (existing is not null)
        {
            return;
        }

        var activity = await _activities.GetByIdAsync(activityId, cancellationToken);
        if (activity is null)
        {
            throw new InvalidOperationException("Activity is not available.");
        }

        activity.EnsureEnabled();
        var now = _clock.GetUtcNow();
        var session = new ActivitySession(now, Guid.NewGuid(), room.Id, activity.Id);
        await _sessions.AddSessionAsync(session, cancellationToken);
        var members = await _rooms.ListActiveParticipantsAsync(room.Id, cancellationToken);
        foreach (var member in members)
        {
            await _sessions.AddParticipantAsync(
                new ActivityParticipant(now, Guid.NewGuid(), session.Id, member.GuestSessionId),
                cancellationToken
            );
        }
    }
}

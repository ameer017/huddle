using Application.Activities.Core;
using Domain.Activities;
using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Activities.Command;

public sealed class AdvanceActivities
{
    private readonly IActivitySessionStore _sessions;
    private readonly IActivityStore _activities;
    private readonly IRoomStore _rooms;
    private readonly ActivityPlayLoader _loader;
    private readonly IActivityNotifier _notifier;
    private readonly ActivitySettings _settings;
    private readonly TimeProvider _clock;

    public AdvanceActivities(
        IActivitySessionStore sessions,
        IActivityStore activities,
        IRoomStore rooms,
        ActivityPlayLoader loader,
        IActivityNotifier notifier,
        ActivitySettings settings,
        TimeProvider clock
    )
    {
        _sessions = sessions;
        _activities = activities;
        _rooms = rooms;
        _loader = loader;
        _notifier = notifier;
        _settings = settings;
        _clock = clock;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var live = await _sessions.ListLiveAsync(cancellationToken);
        foreach (var session in live)
        {
            await AdvanceSessionAsync(session.Id, session.RoomId, cancellationToken);
        }
    }

    public async Task AdvanceIfDueAsync(
        ActivitySession session,
        CancellationToken cancellationToken = default
    )
    {
        if (!session.IsLive)
        {
            return;
        }

        await AdvanceSessionAsync(session.Id, session.RoomId, cancellationToken);
    }

    public async Task<bool> AdvanceDueInPlaceAsync(
        ActivitySession session,
        CancellationToken cancellationToken = default
    )
    {
        if (!session.IsLive)
        {
            return false;
        }

        var changed = false;
        for (var step = 0; step < 32; step++)
        {
            if (!session.IsLive)
            {
                break;
            }

            var play = await _loader.LoadAsync(session, cancellationToken);
            var now = _clock.GetUtcNow();
            var module = await ModuleAsync(session, cancellationToken);
            var expired = play.CurrentRound.HasExpired(now);
            if (!expired && !module.AllSubmitted(play))
            {
                break;
            }

            var advanceAt = expired ? play.CurrentRound.EndsAt : now;
            module.Advance(play, advanceAt, _settings.Timing, Random.Shared);
            await PersistNewRoundsAsync(play, cancellationToken);
            await _sessions.SaveChangesAsync(cancellationToken);
            changed = true;
        }

        if (session.IsLive)
        {
            var play = await _loader.LoadAsync(session, cancellationToken);
            var now = _clock.GetUtcNow();
            var module = await ModuleAsync(session, cancellationToken);
            if (play.CurrentRound.HasExpired(now) || module.AllSubmitted(play))
            {
                throw new InvalidOperationException("Activity could not catch up to the current phase.");
            }
        }

        return changed;
    }

    private async Task AdvanceSessionAsync(
        Guid sessionId,
        Guid roomId,
        CancellationToken cancellationToken
    )
    {
        var changed = false;
        string? roomPublicId = null;
        await using (await ActivityRoomGate.AcquireAsync(roomId, cancellationToken))
        {
            await _sessions.ExecuteInTransactionAsync(
                async ct =>
                {
                    changed = false;
                    var session = await _sessions.GetByRoomIdAsync(roomId, ct);
                    if (session is null || session.Id != sessionId || !session.IsLive)
                    {
                        return;
                    }

                    var room = await _rooms.GetByIdAsync(roomId, ct);
                    if (room is null)
                    {
                        return;
                    }

                    roomPublicId = room.PublicId;
                    changed = await AdvanceDueInPlaceAsync(session, ct);
                },
                cancellationToken
            );
        }

        if (changed && roomPublicId is not null)
        {
            await _notifier.NotifyRoomAsync(roomPublicId, cancellationToken);
        }
    }

    private async Task PersistNewRoundsAsync(ActivityPlay play, CancellationToken cancellationToken)
    {
        var stored = await _sessions.ListRoundsAsync(play.Session.Id, cancellationToken);
        var storedIds = stored.Select(round => round.Id).ToHashSet();
        foreach (var round in play.Rounds.Where(round => !storedIds.Contains(round.Id)))
        {
            await _sessions.AddRoundAsync(round, cancellationToken);
        }
    }

    private async Task<IActivityModule> ModuleAsync(
        ActivitySession session,
        CancellationToken cancellationToken
    )
    {
        var activity = await _activities.GetByIdAsync(session.ActivityId, cancellationToken)
            ?? throw new ActivityNotFoundException();
        return ActivityModuleCatalog.Require(activity.Slug);
    }
}

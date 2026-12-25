using Domain.Activities;

namespace Application.Activities.Core;

public sealed class ActivityPlayLoader
{
    private readonly IActivitySessionStore _sessions;

    public ActivityPlayLoader(IActivitySessionStore sessions)
    {
        _sessions = sessions;
    }

    public async Task<ActivityPlay> LoadAsync(
        ActivitySession session,
        CancellationToken cancellationToken = default
    )
    {
        var participants = (await _sessions.ListParticipantsAsync(session.Id, cancellationToken)).ToList();
        var rounds = (await _sessions.ListRoundsAsync(session.Id, cancellationToken)).ToList();
        var responses = (await _sessions.ListResponsesAsync(session.Id, cancellationToken)).ToList();
        return new ActivityPlay(session, participants, rounds, responses);
    }
}

using Domain.Activities;
using Domain.Guests;
using Domain.Matchmaking;

namespace Application.Activities.Core;

public sealed class ActivityViewFactory
{
    private readonly IGuestSessionStore _guests;
    private readonly IActivityStore _activities;

    public ActivityViewFactory(IGuestSessionStore guests, IActivityStore activities)
    {
        _guests = guests;
        _activities = activities;
    }

    public async Task<ActivitySnapshot> CreateAsync(
        string roomPublicId,
        ActivityPlay play,
        Guid? viewerGuestSessionId,
        CancellationToken cancellationToken = default
    )
    {
        var activity = await _activities.GetByIdAsync(play.Session.ActivityId, cancellationToken)
            ?? throw new ActivityNotFoundException();
        var module = ActivityModuleCatalog.Require(activity.Slug);
        var identities = await LoadIdentitiesAsync(play, cancellationToken);
        var publicIds = identities.ToDictionary(item => item.Key, item => item.Value.PublicId);
        var phase = play.Session.Status == ActivitySessionStatus.Pending
            ? ActivityPhases.Lobby
            : play.Session.Status == ActivitySessionStatus.Completed
                ? ActivityPhases.Completed
                : play.Session.Status == ActivitySessionStatus.Abandoned
                    ? ActivityPhases.Abandoned
                    : play.CurrentRound.Phase;
        DateTimeOffset? endsAt = play.Session.IsLive ? play.CurrentRound.EndsAt : null;
        var submittedType = SubmittedType(activity.Slug, phase);
        var players = new List<ActivityPlayerView>();
        foreach (var participant in play.Participants.Where(player => player.IsActive))
        {
            if (!identities.TryGetValue(participant.GuestSessionId, out var identity))
            {
                continue;
            }

            var submitted = submittedType is not null
                && play.HasSubmitted(participant.GuestSessionId, submittedType);
            players.Add(
                new ActivityPlayerView(
                    identity.PublicId,
                    identity.Nickname,
                    identity.AvatarId,
                    participant.Score,
                    submitted
                )
            );
        }

        object? privateState = null;
        if (viewerGuestSessionId is Guid viewerId)
        {
            var viewer = play.Participants.FirstOrDefault(player =>
                player.GuestSessionId == viewerId && player.IsActive
            );
            if (viewer is not null && play.Session.Status != ActivitySessionStatus.Pending)
            {
                privateState = module.PrivateView(play, viewer, publicIds);
            }
        }

        return new ActivitySnapshot(
            roomPublicId,
            activity.Slug,
            ActivityMapper.ToApiValue(play.Session.Status),
            play.Session.CurrentRound,
            phase,
            endsAt,
            players,
            module.PublicView(play, publicIds),
            privateState
        );
    }

    public async Task<IReadOnlyDictionary<string, Guid>> ReverseIdsAsync(
        ActivityPlay play,
        CancellationToken cancellationToken = default
    )
    {
        var identities = await LoadIdentitiesAsync(play, cancellationToken);
        return identities.ToDictionary(item => item.Value.PublicId, item => item.Key);
    }

    private async Task<Dictionary<Guid, GuestIdentity>> LoadIdentitiesAsync(
        ActivityPlay play,
        CancellationToken cancellationToken
    )
    {
        var identities = new Dictionary<Guid, GuestIdentity>();
        foreach (var participant in play.Participants)
        {
            var guest = await _guests.GetByIdAsync(participant.GuestSessionId, cancellationToken);
            if (guest?.Nickname is null || guest.AvatarId is null)
            {
                continue;
            }

            identities[guest.Id] = new GuestIdentity(guest.PublicId, guest.Nickname, guest.AvatarId);
        }

        return identities;
    }

    private static string? SubmittedType(string slug, string phase)
    {
        if (slug == "would-you-rather" && phase == ActivityPhases.Voting)
        {
            return ActivityResponseTypes.Vote;
        }

        if (slug == "trivia" && phase == ActivityPhases.Answering)
        {
            return ActivityResponseTypes.Answer;
        }

        if (slug == "impostor" && phase == ActivityPhases.Clues)
        {
            return ActivityResponseTypes.Clue;
        }

        if (slug == "impostor" && phase == ActivityPhases.Voting)
        {
            return ActivityResponseTypes.ImpostorVote;
        }

        return null;
    }

    private sealed record GuestIdentity(string PublicId, string Nickname, string AvatarId);
}

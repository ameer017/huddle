using Domain.Matchmaking;

namespace Domain.Activities;

public sealed class ImpostorModule : IActivityModule
{
    public string Slug => ActivityCatalog.Impostor.Slug;

    public int RoundCount(ActivityTiming timing) => timing.ImpostorRoundCount;

    public void Start(ActivityPlay play, DateTimeOffset now, ActivityTiming timing, Random random)
    {
        play.Session.Start(now, "{}", "{}");
        OpenRound(play, 1, now, timing, random);
    }

    public ActivityResponse Accept(
        ActivityPlay play,
        ActivityParticipant player,
        ActivityAction action,
        DateTimeOffset now,
        IReadOnlyDictionary<string, Guid> publicIds
    )
    {
        var phase = play.CurrentRound.Phase;
        if (phase == ActivityPhases.Clues)
        {
            return AcceptClue(play, player, action, now);
        }

        if (phase == ActivityPhases.Voting)
        {
            return AcceptVote(play, player, action, now, publicIds);
        }

        throw new InvalidOperationException("Find the Impostor is not accepting actions.");
    }

    public bool AllSubmitted(ActivityPlay play)
    {
        var phase = play.CurrentRound.Phase;
        if (phase == ActivityPhases.Clues)
        {
            return play.ActivePlayers.All(player =>
                play.HasSubmitted(player.GuestSessionId, ActivityResponseTypes.Clue)
            );
        }

        if (phase == ActivityPhases.Voting)
        {
            return play.ActivePlayers.All(player =>
                play.HasSubmitted(player.GuestSessionId, ActivityResponseTypes.ImpostorVote)
            );
        }

        return false;
    }

    public void Advance(ActivityPlay play, DateTimeOffset now, ActivityTiming timing, Random random)
    {
        var phase = play.CurrentRound.Phase;
        if (phase == ActivityPhases.Roles)
        {
            Move(play, ActivityPhases.Clues, now, now.Add(timing.ImpostorClue));
            return;
        }

        if (phase == ActivityPhases.Clues)
        {
            Move(play, ActivityPhases.Discussion, now, now.Add(timing.ImpostorDiscussion));
            return;
        }

        if (phase == ActivityPhases.Discussion)
        {
            Move(play, ActivityPhases.Voting, now, now.Add(timing.ImpostorVote));
            return;
        }

        if (phase == ActivityPhases.Voting)
        {
            Reveal(play, now, timing);
            return;
        }

        if (phase != ActivityPhases.Revealing)
        {
            throw new InvalidOperationException("Find the Impostor cannot advance from this phase.");
        }

        if (play.Session.CurrentRound >= RoundCount(timing))
        {
            play.Session.Complete(now, ActivityJson.Serialize(PublicView(play, EmptyIds)));
            return;
        }

        var next = play.Session.CurrentRound + 1;
        OpenRound(play, next, now, timing, random);
        play.Session.SetRound(next, ActivitySessionStatus.InProgress, play.CurrentRound.PublicState);
    }

    public object PublicView(ActivityPlay play, IReadOnlyDictionary<Guid, string> publicIds)
    {
        if (play.Session.Status == ActivitySessionStatus.Pending)
        {
            return new ImpostorPublicState("", 0, play.ActivePlayers.Count, null, null, null, null, null);
        }

        var secret = CurrentSecret(play);
        var phase = play.CurrentRound.Phase;
        var clues = play.CurrentResponses(ActivityResponseTypes.Clue);
        var votes = play.CurrentResponses(ActivityResponseTypes.ImpostorVote);
        var submitted = phase == ActivityPhases.Voting || phase == ActivityPhases.Revealing
            ? votes.Count
            : clues.Count;
        var revealing =
            phase == ActivityPhases.Revealing
            || play.Session.Status == ActivitySessionStatus.Completed;
        IReadOnlyList<ImpostorClueView>? clueViews = null;
        if (phase is ActivityPhases.Discussion or ActivityPhases.Voting or ActivityPhases.Revealing
            || play.Session.Status == ActivitySessionStatus.Completed)
        {
            clueViews = clues
                .Select(clue => new ImpostorClueView(
                    PublicId(publicIds, clue.GuestSessionId),
                    ReadClue(clue)
                ))
                .ToList();
        }

        IReadOnlyList<ImpostorVoteView>? voteViews = null;
        string? impostorPublicId = null;
        string? word = null;
        string? outcome = null;
        if (revealing)
        {
            voteViews = votes
                .Select(vote => new ImpostorVoteView(
                    PublicId(publicIds, vote.GuestSessionId),
                    PublicId(publicIds, ReadVote(vote))
                ))
                .ToList();
            impostorPublicId = PublicId(publicIds, secret.ImpostorGuestSessionId);
            word = secret.Word;
            outcome = Outcome(play, secret);
        }

        return new ImpostorPublicState(
            secret.Category,
            submitted,
            play.ActivePlayers.Count,
            clueViews,
            voteViews,
            impostorPublicId,
            word,
            outcome
        );
    }

    public object PrivateView(
        ActivityPlay play,
        ActivityParticipant viewer,
        IReadOnlyDictionary<Guid, string> publicIds
    )
    {
        if (play.Session.Status == ActivitySessionStatus.Pending)
        {
            return new ImpostorPrivateState(null, null, null, null);
        }

        var secret = CurrentSecret(play);
        var isImpostor = viewer.GuestSessionId == secret.ImpostorGuestSessionId;
        var clue = play
            .CurrentResponses(ActivityResponseTypes.Clue)
            .FirstOrDefault(response => response.GuestSessionId == viewer.GuestSessionId);
        var vote = play
            .CurrentResponses(ActivityResponseTypes.ImpostorVote)
            .FirstOrDefault(response => response.GuestSessionId == viewer.GuestSessionId);
        return new ImpostorPrivateState(
            isImpostor ? ImpostorCatalog.ImpostorRole : ImpostorCatalog.CivilianRole,
            isImpostor ? null : secret.Word,
            clue is null ? null : ReadClue(clue),
            vote is null ? null : PublicId(publicIds, ReadVote(vote))
        );
    }

    private static readonly IReadOnlyDictionary<Guid, string> EmptyIds =
        new Dictionary<Guid, string>();

    private static void OpenRound(
        ActivityPlay play,
        int roundNumber,
        DateTimeOffset now,
        ActivityTiming timing,
        Random random
    )
    {
        var players = play.ActivePlayers;
        if (players.Count == 0)
        {
            throw new InvalidOperationException("Find the Impostor needs players.");
        }

        var word = ImpostorCatalog.Deal(random);
        var impostor = players[random.Next(players.Count)];
        foreach (var player in play.Participants)
        {
            player.AssignRole(
                player.GuestSessionId == impostor.GuestSessionId
                    ? ImpostorCatalog.ImpostorRole
                    : ImpostorCatalog.CivilianRole
            );
        }

        var secret = new ImpostorSecretState(word.Category, word.Word, impostor.GuestSessionId);
        var publicState = new ImpostorPublicState(
            word.Category,
            0,
            players.Count,
            null,
            null,
            null,
            null,
            null
        );
        play.Rounds.Add(
            new ActivityRound(
                now,
                Guid.NewGuid(),
                play.Session.Id,
                roundNumber,
                ActivityPhases.Roles,
                now.Add(timing.ImpostorRoles),
                ActivityJson.Serialize(secret),
                ActivityJson.Serialize(publicState)
            )
        );
        if (roundNumber == 1)
        {
            play.Session.SetRound(
                1,
                ActivitySessionStatus.InProgress,
                ActivityJson.Serialize(publicState)
            );
        }
    }

    private static ActivityResponse AcceptClue(
        ActivityPlay play,
        ActivityParticipant player,
        ActivityAction action,
        DateTimeOffset now
    )
    {
        if (play.HasSubmitted(player.GuestSessionId, ActivityResponseTypes.Clue))
        {
            throw new InvalidOperationException("Clue already submitted.");
        }

        var clue = NormalizeClue(action.Clue);
        return new ActivityResponse(
            now,
            Guid.NewGuid(),
            play.Session.Id,
            play.CurrentRound.Id,
            player.GuestSessionId,
            ActivityResponseTypes.Clue,
            ActivityJson.Serialize(new ImpostorCluePayload(clue))
        );
    }

    private static ActivityResponse AcceptVote(
        ActivityPlay play,
        ActivityParticipant player,
        ActivityAction action,
        DateTimeOffset now,
        IReadOnlyDictionary<string, Guid> publicIds
    )
    {
        if (play.HasSubmitted(player.GuestSessionId, ActivityResponseTypes.ImpostorVote))
        {
            throw new InvalidOperationException("Vote already submitted.");
        }

        if (string.IsNullOrWhiteSpace(action.TargetPublicId))
        {
            throw new ArgumentException("Vote target is required.", nameof(action));
        }

        if (!publicIds.TryGetValue(action.TargetPublicId.Trim(), out var targetId))
        {
            throw new ArgumentException("Vote target is not in this activity.", nameof(action));
        }

        if (targetId == player.GuestSessionId)
        {
            throw new ArgumentException("You cannot vote for yourself.", nameof(action));
        }

        if (play.ActivePlayers.All(item => item.GuestSessionId != targetId))
        {
            throw new ArgumentException("Vote target is not in this activity.", nameof(action));
        }

        return new ActivityResponse(
            now,
            Guid.NewGuid(),
            play.Session.Id,
            play.CurrentRound.Id,
            player.GuestSessionId,
            ActivityResponseTypes.ImpostorVote,
            ActivityJson.Serialize(new ImpostorVotePayload(targetId))
        );
    }

    private static void Move(
        ActivityPlay play,
        string phase,
        DateTimeOffset now,
        DateTimeOffset endsAt
    )
    {
        var publicState = ActivityJson.Serialize(PublicViewAfterMove(play, phase));
        play.CurrentRound.MoveTo(phase, now, endsAt, publicState);
        play.Session.SetRound(play.Session.CurrentRound, ActivitySessionStatus.InProgress, publicState);
    }

    private static object PublicViewAfterMove(ActivityPlay play, string phase)
    {
        var secret = CurrentSecret(play);
        var clues = play.CurrentResponses(ActivityResponseTypes.Clue);
        IReadOnlyList<ImpostorClueView>? clueViews = null;
        if (phase is ActivityPhases.Discussion or ActivityPhases.Voting)
        {
            clueViews = clues
                .Select(clue => new ImpostorClueView("", ReadClue(clue)))
                .ToList();
        }

        return new ImpostorPublicState(
            secret.Category,
            clues.Count,
            play.ActivePlayers.Count,
            clueViews,
            null,
            null,
            null,
            null
        );
    }

    private void Reveal(ActivityPlay play, DateTimeOffset now, ActivityTiming timing)
    {
        var secret = CurrentSecret(play);
        var caught = Outcome(play, secret) == "civilians";
        foreach (var player in play.ActivePlayers)
        {
            var isImpostor = player.GuestSessionId == secret.ImpostorGuestSessionId;
            if (caught && !isImpostor)
            {
                player.AddScore(ActivityLimits.ImpostorCivilianScore);
            }
            else if (!caught && isImpostor)
            {
                player.AddScore(ActivityLimits.ImpostorSurvivorScore);
            }
        }

        play.CurrentRound.MoveTo(
            ActivityPhases.Revealing,
            now,
            now.Add(timing.ImpostorReveal),
            play.CurrentRound.PublicState
        );
        var publicState = ActivityJson.Serialize(PublicView(play, EmptyIds));
        play.CurrentRound.SetPublicState(publicState);
        play.Session.SetRound(
            play.Session.CurrentRound,
            ActivitySessionStatus.Revealing,
            publicState
        );
    }

    private static string Outcome(ActivityPlay play, ImpostorSecretState secret)
    {
        var votes = play.CurrentResponses(ActivityResponseTypes.ImpostorVote);
        if (votes.Count == 0)
        {
            return "impostor";
        }

        var tally = votes
            .GroupBy(ReadVote)
            .Select(group => (Target: group.Key, Count: group.Count()))
            .OrderByDescending(item => item.Count)
            .ToList();
        var top = tally[0];
        var tied = tally.Count > 1 && tally[1].Count == top.Count;
        return !tied && top.Target == secret.ImpostorGuestSessionId ? "civilians" : "impostor";
    }

    private static ImpostorSecretState CurrentSecret(ActivityPlay play) =>
        ActivityJson.Deserialize<ImpostorSecretState>(play.CurrentRound.SecretState);

    private static string NormalizeClue(string? clue)
    {
        if (string.IsNullOrWhiteSpace(clue))
        {
            throw new ArgumentException("Clue is required.", nameof(clue));
        }

        var trimmed = clue.Trim();
        if (trimmed.Length > ActivityLimits.MaxClueLength)
        {
            throw new ArgumentException("Clue must be 1 to 40 characters.", nameof(clue));
        }

        if (trimmed.Contains(' ', StringComparison.Ordinal))
        {
            throw new ArgumentException("Clue must be one word.", nameof(clue));
        }

        return trimmed;
    }

    private static string ReadClue(ActivityResponse response) =>
        ActivityJson.Deserialize<ImpostorCluePayload>(response.Payload).Clue;

    private static Guid ReadVote(ActivityResponse response) =>
        ActivityJson.Deserialize<ImpostorVotePayload>(response.Payload).TargetGuestSessionId;

    private static string PublicId(IReadOnlyDictionary<Guid, string> publicIds, Guid guestSessionId) =>
        publicIds.TryGetValue(guestSessionId, out var publicId) ? publicId : "";
}

using Domain.Matchmaking;

namespace Domain.Activities;

public sealed class WouldYouRatherModule : IActivityModule
{
    public string Slug => ActivityCatalog.WouldYouRather.Slug;

    public int RoundCount(ActivityTiming timing) => timing.RoundCount;

    public void Start(ActivityPlay play, DateTimeOffset now, ActivityTiming timing, Random random) =>
        Start(play, now, timing, WouldYouRatherCatalog.Deal(RoundCount(timing), random));

    public void Start(
        ActivityPlay play,
        DateTimeOffset now,
        ActivityTiming timing,
        IReadOnlyList<WouldYouRatherPrompt> prompts
    )
    {
        var roundCount = RoundCount(timing);
        if (prompts.Count < roundCount)
        {
            throw new ArgumentException("Not enough Would You Rather prompts.", nameof(prompts));
        }

        var deck = new WouldYouRatherDeck(prompts.Take(roundCount).ToList());
        play.Session.Start(now, ActivityJson.Serialize(deck), "{}");
        OpenRound(play, 1, now, timing, deck);
    }

    public ActivityResponse Accept(
        ActivityPlay play,
        ActivityParticipant player,
        ActivityAction action,
        DateTimeOffset now,
        IReadOnlyDictionary<string, Guid> publicIds
    )
    {
        EnsurePhase(play, ActivityPhases.Voting);
        if (play.HasSubmitted(player.GuestSessionId, ActivityResponseTypes.Vote))
        {
            throw new InvalidOperationException("Vote already submitted.");
        }

        var vote = NormalizeVote(action.Vote);
        return new ActivityResponse(
            now,
            Guid.NewGuid(),
            play.Session.Id,
            play.CurrentRound.Id,
            player.GuestSessionId,
            ActivityResponseTypes.Vote,
            ActivityJson.Serialize(new WouldYouRatherVotePayload(vote))
        );
    }

    public bool AllSubmitted(ActivityPlay play) =>
        play.CurrentRound.Phase == ActivityPhases.Voting
        && play.ActivePlayers.All(player =>
            play.HasSubmitted(player.GuestSessionId, ActivityResponseTypes.Vote)
        );

    public void Advance(ActivityPlay play, DateTimeOffset now, ActivityTiming timing, Random random)
    {
        var round = play.CurrentRound;
        var deck = ActivityJson.Deserialize<WouldYouRatherDeck>(play.Session.SecretState);
        if (round.Phase == ActivityPhases.Voting)
        {
            Reveal(play, now, timing, deck);
            return;
        }

        if (round.Phase == ActivityPhases.Revealing)
        {
            Discuss(play, now, timing);
            return;
        }

        if (round.Phase != ActivityPhases.Discussion)
        {
            throw new InvalidOperationException("Would You Rather cannot advance from this phase.");
        }

        if (play.Session.CurrentRound >= RoundCount(timing))
        {
            play.Session.Complete(now, ActivityJson.Serialize(PublicView(play, EmptyIds)));
            return;
        }

        var next = play.Session.CurrentRound + 1;
        OpenRound(play, next, now, timing, deck);
        play.Session.SetRound(next, ActivitySessionStatus.InProgress, roundPublic(play));
    }

    public object PublicView(ActivityPlay play, IReadOnlyDictionary<Guid, string> publicIds)
    {
        if (play.Session.Status == ActivitySessionStatus.Pending)
        {
            return new WouldYouRatherPublicState("", "", "", 0, play.ActivePlayers.Count, null, null, null);
        }

        var prompt = CurrentPrompt(play);
        var votes = play.CurrentResponses(ActivityResponseTypes.Vote);
        var revealing =
            play.CurrentRound.Phase == ActivityPhases.Revealing
            || play.CurrentRound.Phase == ActivityPhases.Discussion
            || play.Session.Status == ActivitySessionStatus.Completed;
        int? votesA = null;
        int? votesB = null;
        IReadOnlyList<WouldYouRatherVoteView>? revealed = null;
        if (revealing)
        {
            votesA = votes.Count(vote => ReadVote(vote) == "a");
            votesB = votes.Count(vote => ReadVote(vote) == "b");
            revealed = votes
                .Select(vote => new WouldYouRatherVoteView(
                    PublicId(publicIds, vote.GuestSessionId),
                    ReadVote(vote)
                ))
                .ToList();
        }

        return new WouldYouRatherPublicState(
            prompt.Prompt,
            prompt.OptionA,
            prompt.OptionB,
            votes.Count,
            play.ActivePlayers.Count,
            votesA,
            votesB,
            revealed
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
            return new WouldYouRatherPrivateState(null);
        }

        var vote = play
            .CurrentResponses(ActivityResponseTypes.Vote)
            .FirstOrDefault(response => response.GuestSessionId == viewer.GuestSessionId);
        return new WouldYouRatherPrivateState(vote is null ? null : ReadVote(vote));
    }

    private static readonly IReadOnlyDictionary<Guid, string> EmptyIds =
        new Dictionary<Guid, string>();

    private static void OpenRound(
        ActivityPlay play,
        int roundNumber,
        DateTimeOffset now,
        ActivityTiming timing,
        WouldYouRatherDeck deck
    )
    {
        var prompt = deck.Prompts[roundNumber - 1];
        var publicState = new WouldYouRatherPublicState(
            prompt.Prompt,
            prompt.OptionA,
            prompt.OptionB,
            0,
            play.ActivePlayers.Count,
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
                ActivityPhases.Voting,
                now.Add(timing.WouldYouRatherVote),
                "{}",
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

    private static void Reveal(
        ActivityPlay play,
        DateTimeOffset now,
        ActivityTiming timing,
        WouldYouRatherDeck deck
    )
    {
        var prompt = deck.Prompts[play.Session.CurrentRound - 1];
        var votes = play.CurrentResponses(ActivityResponseTypes.Vote);
        var publicState = new WouldYouRatherPublicState(
            prompt.Prompt,
            prompt.OptionA,
            prompt.OptionB,
            votes.Count,
            play.ActivePlayers.Count,
            votes.Count(vote => ReadVote(vote) == "a"),
            votes.Count(vote => ReadVote(vote) == "b"),
            null
        );
        play.CurrentRound.MoveTo(
            ActivityPhases.Revealing,
            now,
            now.Add(timing.WouldYouRatherReveal),
            ActivityJson.Serialize(publicState)
        );
        play.Session.SetRound(
            play.Session.CurrentRound,
            ActivitySessionStatus.Revealing,
            ActivityJson.Serialize(publicState)
        );
    }

    private void Discuss(ActivityPlay play, DateTimeOffset now, ActivityTiming timing)
    {
        var publicState = ActivityJson.Serialize(PublicView(play, EmptyIds));
        play.CurrentRound.MoveTo(
            ActivityPhases.Discussion,
            now,
            now.Add(timing.WouldYouRatherDiscussion),
            publicState
        );
        play.Session.SetRound(
            play.Session.CurrentRound,
            ActivitySessionStatus.InProgress,
            publicState
        );
    }

    private static WouldYouRatherPrompt CurrentPrompt(ActivityPlay play)
    {
        var deck = ActivityJson.Deserialize<WouldYouRatherDeck>(play.Session.SecretState);
        return deck.Prompts[play.Session.CurrentRound - 1];
    }

    private static string roundPublic(ActivityPlay play) => play.CurrentRound.PublicState;

    private static void EnsurePhase(ActivityPlay play, string phase)
    {
        if (!play.Session.IsLive || play.CurrentRound.Phase != phase)
        {
            throw new InvalidOperationException("Would You Rather is not accepting votes.");
        }
    }

    private static string NormalizeVote(string? vote)
    {
        if (string.Equals(vote, "a", StringComparison.OrdinalIgnoreCase))
        {
            return "a";
        }

        if (string.Equals(vote, "b", StringComparison.OrdinalIgnoreCase))
        {
            return "b";
        }

        throw new ArgumentException("Vote must be a or b.", nameof(vote));
    }

    private static string ReadVote(ActivityResponse response) =>
        ActivityJson.Deserialize<WouldYouRatherVotePayload>(response.Payload).Vote;

    private static string PublicId(IReadOnlyDictionary<Guid, string> publicIds, Guid guestSessionId) =>
        publicIds.TryGetValue(guestSessionId, out var publicId) ? publicId : "";
}

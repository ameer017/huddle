using Domain.Matchmaking;

namespace Domain.Activities;

public sealed class TriviaModule : IActivityModule
{
    public string Slug => ActivityCatalog.Trivia.Slug;

    public int RoundCount(ActivityTiming timing) => timing.RoundCount;

    public void Start(ActivityPlay play, DateTimeOffset now, ActivityTiming timing, Random random) =>
        Start(play, now, timing, TriviaCatalog.Deal(RoundCount(timing), random));

    public void Start(
        ActivityPlay play,
        DateTimeOffset now,
        ActivityTiming timing,
        IReadOnlyList<TriviaQuestion> questions
    )
    {
        var roundCount = RoundCount(timing);
        if (questions.Count < roundCount)
        {
            throw new ArgumentException("Not enough trivia questions.", nameof(questions));
        }

        var deck = new TriviaDeck(questions.Take(roundCount).ToList());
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
        EnsurePhase(play, ActivityPhases.Answering);
        if (play.HasSubmitted(player.GuestSessionId, ActivityResponseTypes.Answer))
        {
            throw new InvalidOperationException("Answer already submitted.");
        }

        var optionIndex = action.OptionIndex
            ?? throw new ArgumentException("Option is required.", nameof(action));
        if (optionIndex < 0 || optionIndex >= ActivityLimits.TriviaOptionCount)
        {
            throw new ArgumentException("Option is not valid.", nameof(action));
        }

        return new ActivityResponse(
            now,
            Guid.NewGuid(),
            play.Session.Id,
            play.CurrentRound.Id,
            player.GuestSessionId,
            ActivityResponseTypes.Answer,
            ActivityJson.Serialize(new TriviaAnswerPayload(optionIndex))
        );
    }

    public bool AllSubmitted(ActivityPlay play) =>
        play.CurrentRound.Phase == ActivityPhases.Answering
        && play.ActivePlayers.All(player =>
            play.HasSubmitted(player.GuestSessionId, ActivityResponseTypes.Answer)
        );

    public void Advance(ActivityPlay play, DateTimeOffset now, ActivityTiming timing, Random random)
    {
        var round = play.CurrentRound;
        var deck = ActivityJson.Deserialize<TriviaDeck>(play.Session.SecretState);
        if (round.Phase == ActivityPhases.Answering)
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
            throw new InvalidOperationException("Trivia cannot advance from this phase.");
        }

        if (play.Session.CurrentRound >= RoundCount(timing))
        {
            play.Session.Complete(now, ActivityJson.Serialize(PublicView(play, EmptyIds)));
            return;
        }

        var next = play.Session.CurrentRound + 1;
        OpenRound(play, next, now, timing, deck);
        play.Session.SetRound(next, ActivitySessionStatus.InProgress, play.CurrentRound.PublicState);
    }

    public object PublicView(ActivityPlay play, IReadOnlyDictionary<Guid, string> publicIds)
    {
        var leaderboard = Leaderboard(play, publicIds);
        if (play.Session.Status == ActivitySessionStatus.Pending)
        {
            return new TriviaPublicState("", [], 0, play.ActivePlayers.Count, null, null, leaderboard);
        }

        var question = CurrentQuestion(play);
        var answers = play.CurrentResponses(ActivityResponseTypes.Answer);
        var revealing =
            play.CurrentRound.Phase == ActivityPhases.Revealing
            || play.CurrentRound.Phase == ActivityPhases.Discussion
            || play.Session.Status == ActivitySessionStatus.Completed;
        IReadOnlyList<TriviaAnswerView>? revealed = null;
        int? correctIndex = null;
        if (revealing)
        {
            correctIndex = question.CorrectIndex;
            revealed = answers
                .Select(answer =>
                {
                    var optionIndex = ReadAnswer(answer);
                    var player = play.Participants.First(item =>
                        item.GuestSessionId == answer.GuestSessionId
                    );
                    return new TriviaAnswerView(
                        PublicId(publicIds, answer.GuestSessionId),
                        optionIndex,
                        optionIndex == question.CorrectIndex,
                        0
                    );
                })
                .ToList();
        }

        return new TriviaPublicState(
            question.Prompt,
            question.Options,
            answers.Count,
            play.ActivePlayers.Count,
            correctIndex,
            revealed,
            leaderboard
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
            return new TriviaPrivateState(null);
        }

        var answer = play
            .CurrentResponses(ActivityResponseTypes.Answer)
            .FirstOrDefault(response => response.GuestSessionId == viewer.GuestSessionId);
        return new TriviaPrivateState(answer is null ? null : ReadAnswer(answer));
    }

    private static readonly IReadOnlyDictionary<Guid, string> EmptyIds =
        new Dictionary<Guid, string>();

    private static void OpenRound(
        ActivityPlay play,
        int roundNumber,
        DateTimeOffset now,
        ActivityTiming timing,
        TriviaDeck deck
    )
    {
        var question = deck.Questions[roundNumber - 1];
        var publicState = new TriviaPublicState(
            question.Prompt,
            question.Options,
            0,
            play.ActivePlayers.Count,
            null,
            null,
            []
        );
        play.Rounds.Add(
            new ActivityRound(
                now,
                Guid.NewGuid(),
                play.Session.Id,
                roundNumber,
                ActivityPhases.Answering,
                now.Add(timing.TriviaAnswer),
                ActivityJson.Serialize(new TriviaRoundSecret(question.CorrectIndex)),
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
        TriviaDeck deck
    )
    {
        var question = deck.Questions[play.Session.CurrentRound - 1];
        var round = play.CurrentRound;
        var duration = round.EndsAt - round.StartedAt;
        foreach (var answer in play.CurrentResponses(ActivityResponseTypes.Answer))
        {
            var optionIndex = ReadAnswer(answer);
            if (optionIndex != question.CorrectIndex)
            {
                continue;
            }

            var player = play.Participants.First(item => item.GuestSessionId == answer.GuestSessionId);
            player.AddScore(Score(answer.CreatedAt, round.StartedAt, duration));
        }

        var publicState = (TriviaPublicState)PublicViewAfterReveal(play, question);
        round.MoveTo(
            ActivityPhases.Revealing,
            now,
            now.Add(timing.TriviaReveal),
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
            now.Add(timing.TriviaDiscussion),
            publicState
        );
        play.Session.SetRound(
            play.Session.CurrentRound,
            ActivitySessionStatus.InProgress,
            publicState
        );
    }

    private static object PublicViewAfterReveal(ActivityPlay play, TriviaQuestion question)
    {
        var answers = play.CurrentResponses(ActivityResponseTypes.Answer);
        return new TriviaPublicState(
            question.Prompt,
            question.Options,
            answers.Count,
            play.ActivePlayers.Count,
            question.CorrectIndex,
            answers
                .Select(answer =>
                {
                    var optionIndex = ReadAnswer(answer);
                    return new TriviaAnswerView(
                        "",
                        optionIndex,
                        optionIndex == question.CorrectIndex,
                        0
                    );
                })
                .ToList(),
            []
        );
    }

    private static int Score(DateTimeOffset answeredAt, DateTimeOffset startedAt, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            return ActivityLimits.TriviaCorrectScore;
        }

        var remaining = duration - (answeredAt - startedAt);
        var ratio = Math.Clamp(remaining.TotalMilliseconds / duration.TotalMilliseconds, 0, 1);
        return ActivityLimits.TriviaCorrectScore
            + (int)Math.Round(ActivityLimits.TriviaTimeBonus * ratio);
    }

    private static IReadOnlyList<TriviaScoreView> Leaderboard(
        ActivityPlay play,
        IReadOnlyDictionary<Guid, string> publicIds
    ) =>
        play
            .Participants.OrderByDescending(player => player.Score)
            .ThenBy(player => PublicId(publicIds, player.GuestSessionId))
            .Select(player => new TriviaScoreView(
                PublicId(publicIds, player.GuestSessionId),
                player.Score
            ))
            .ToList();

    private static TriviaQuestion CurrentQuestion(ActivityPlay play)
    {
        var deck = ActivityJson.Deserialize<TriviaDeck>(play.Session.SecretState);
        return deck.Questions[play.Session.CurrentRound - 1];
    }

    private static void EnsurePhase(ActivityPlay play, string phase)
    {
        if (!play.Session.IsLive || play.CurrentRound.Phase != phase)
        {
            throw new InvalidOperationException("Trivia is not accepting answers.");
        }
    }

    private static int ReadAnswer(ActivityResponse response) =>
        ActivityJson.Deserialize<TriviaAnswerPayload>(response.Payload).OptionIndex;

    private static string PublicId(IReadOnlyDictionary<Guid, string> publicIds, Guid guestSessionId) =>
        publicIds.TryGetValue(guestSessionId, out var publicId) ? publicId : "";

    private sealed record TriviaRoundSecret(int CorrectIndex);
}

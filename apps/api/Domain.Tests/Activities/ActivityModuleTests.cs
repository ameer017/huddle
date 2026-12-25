using System.Text.Json;
using Domain.Activities;
using Domain.Matchmaking;

namespace Domain.Tests.Activities;

public class ActivityModuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Trivia_hides_the_correct_option_until_reveal()
    {
        var play = Start(new TriviaModule(), 2);
        var view = (TriviaPublicState)new TriviaModule().PublicView(play, Ids(play));

        Assert.Null(view.CorrectIndex);
        Assert.Null(view.Answers);
        Assert.Equal(4, view.Options.Count);
    }

    [Fact]
    public void WouldYouRather_hides_individual_votes_until_reveal()
    {
        var module = new WouldYouRatherModule();
        var play = Start(module, 2);
        var first = play.ActivePlayers[0];
        play.Responses.Add(
            module.Accept(
                play,
                first,
                new ActivityAction("a", null, null, null),
                Now,
                Reverse(play)
            )
        );

        var view = (WouldYouRatherPublicState)module.PublicView(play, Ids(play));

        Assert.Null(view.Votes);
        Assert.Null(view.VotesA);
        Assert.Null(view.VotesB);
        Assert.Equal(1, view.SubmittedCount);
    }

    [Fact]
    public void WouldYouRather_keeps_revealed_votes_during_discussion()
    {
        var module = new WouldYouRatherModule();
        var play = Start(module, 2);
        var timing = new ActivityTiming();
        foreach (var player in play.ActivePlayers)
        {
            play.Responses.Add(
                module.Accept(
                    play,
                    player,
                    new ActivityAction("a", null, null, null),
                    Now,
                    Reverse(play)
                )
            );
        }

        module.Advance(play, Now, timing, new Random(7));
        module.Advance(play, Now, timing, new Random(7));
        var view = (WouldYouRatherPublicState)module.PublicView(play, Ids(play));

        Assert.Equal(ActivityPhases.Discussion, play.CurrentRound.Phase);
        Assert.NotNull(view.Votes);
        Assert.Equal(2, view.VotesA);
        Assert.Throws<InvalidOperationException>(() =>
            module.Accept(
                play,
                play.ActivePlayers[0],
                new ActivityAction("b", null, null, null),
                Now,
                Reverse(play)
            )
        );
    }

    [Fact]
    public void Trivia_keeps_the_correct_option_during_discussion()
    {
        var module = new TriviaModule();
        var play = Start(module, 2);
        var timing = new ActivityTiming();
        module.Advance(play, Now, timing, new Random(7));
        module.Advance(play, Now, timing, new Random(7));
        var view = (TriviaPublicState)module.PublicView(play, Ids(play));

        Assert.Equal(ActivityPhases.Discussion, play.CurrentRound.Phase);
        Assert.NotNull(view.CorrectIndex);
        Assert.NotNull(view.Answers);
    }

    [Fact]
    public void Impostor_private_view_withholds_the_secret_word()
    {
        var module = new ImpostorModule();
        var play = Start(module, 4);
        var impostor = play.Participants.Single(player => player.Role == ImpostorCatalog.ImpostorRole);
        var civilian = play.Participants.First(player => player.Role == ImpostorCatalog.CivilianRole);
        var ids = Ids(play);

        var impostorView = (ImpostorPrivateState)module.PrivateView(play, impostor, ids);
        var civilianView = (ImpostorPrivateState)module.PrivateView(play, civilian, ids);
        var publicView = (ImpostorPublicState)module.PublicView(play, ids);

        Assert.Equal(ImpostorCatalog.ImpostorRole, impostorView.Role);
        Assert.Null(impostorView.Word);
        Assert.False(string.IsNullOrWhiteSpace(civilianView.Word));
        Assert.Null(publicView.Word);
        Assert.Null(publicView.ImpostorPublicId);
        Assert.All(
            ImpostorCatalog.Words.GroupBy(word => word.Category),
            group => Assert.True(group.Count() >= 2)
        );
        Assert.DoesNotContain(
            civilianView.Word!,
            JsonSerializer.Serialize(impostorView),
            StringComparison.OrdinalIgnoreCase
        );
        foreach (var candidate in ImpostorCatalog.WordsInCategory(publicView.Category))
        {
            Assert.DoesNotContain(
                candidate,
                JsonSerializer.Serialize(publicView),
                StringComparison.OrdinalIgnoreCase
            );
            Assert.DoesNotContain(
                candidate,
                JsonSerializer.Serialize(impostorView),
                StringComparison.OrdinalIgnoreCase
            );
        }
    }

    [Fact]
    public void Trivia_hides_other_players_answers_until_reveal()
    {
        var module = new TriviaModule();
        var play = Start(module, 2);
        var question = CurrentTriviaQuestion(play);
        play.Responses.Add(
            module.Accept(
                play,
                play.ActivePlayers[0],
                new ActivityAction(null, question.CorrectIndex, null, null),
                Now,
                Reverse(play)
            )
        );

        var view = (TriviaPublicState)module.PublicView(play, Ids(play));
        var otherPrivate = (TriviaPrivateState)module.PrivateView(play, play.ActivePlayers[1], Ids(play));

        Assert.Null(view.CorrectIndex);
        Assert.Null(view.Answers);
        Assert.Null(otherPrivate.OptionIndex);
        Assert.All(play.Participants, player => Assert.Equal(0, player.Score));
    }

    [Fact]
    public void Trivia_scores_correct_answers_only_on_reveal()
    {
        var module = new TriviaModule();
        var play = Start(module, 2);
        var question = CurrentTriviaQuestion(play);
        play.Responses.Add(
            module.Accept(
                play,
                play.ActivePlayers[0],
                new ActivityAction(null, question.CorrectIndex, null, null),
                Now,
                Reverse(play)
            )
        );
        play.Responses.Add(
            module.Accept(
                play,
                play.ActivePlayers[1],
                new ActivityAction(null, (question.CorrectIndex + 1) % 4, null, null),
                Now,
                Reverse(play)
            )
        );

        Assert.All(play.Participants, player => Assert.Equal(0, player.Score));
        module.Advance(play, Now, new ActivityTiming(), new Random(7));
        var view = (TriviaPublicState)module.PublicView(play, Ids(play));

        Assert.Equal(question.CorrectIndex, view.CorrectIndex);
        Assert.True(play.ActivePlayers[0].Score >= ActivityLimits.TriviaCorrectScore);
        Assert.Equal(0, play.ActivePlayers[1].Score);
    }

    [Fact]
    public void Impostor_hides_clues_and_votes_until_the_allowed_phase()
    {
        var module = new ImpostorModule();
        var play = Start(module, 4);
        var timing = new ActivityTiming();
        module.Advance(play, Now, timing, new Random(7));
        play.Responses.Add(
            module.Accept(
                play,
                play.ActivePlayers[0],
                new ActivityAction(null, null, "orbit", null),
                Now,
                Reverse(play)
            )
        );

        var duringClues = (ImpostorPublicState)module.PublicView(play, Ids(play));
        Assert.Null(duringClues.Clues);
        Assert.Null(duringClues.Votes);
        Assert.Null(duringClues.Word);
        Assert.Null(duringClues.ImpostorPublicId);

        foreach (var player in play.ActivePlayers.Skip(1))
        {
            play.Responses.Add(
                module.Accept(
                    play,
                    player,
                    new ActivityAction(null, null, "orbit", null),
                    Now,
                    Reverse(play)
                )
            );
        }

        module.Advance(play, Now, timing, new Random(7));
        module.Advance(play, Now, timing, new Random(7));
        var target = play.ActivePlayers[1];
        play.Responses.Add(
            module.Accept(
                play,
                play.ActivePlayers[0],
                new ActivityAction(null, null, null, target.GuestSessionId.ToString("N")),
                Now,
                Reverse(play)
            )
        );
        var duringVotes = (ImpostorPublicState)module.PublicView(play, Ids(play));

        Assert.Equal(ActivityPhases.Voting, play.CurrentRound.Phase);
        Assert.NotNull(duringVotes.Clues);
        Assert.Null(duringVotes.Votes);
        Assert.Null(duringVotes.Word);
        Assert.Null(duringVotes.ImpostorPublicId);
        Assert.All(play.Participants, player => Assert.Equal(0, player.Score));
    }

    [Fact]
    public void Impostor_scores_on_the_server_after_reveal()
    {
        var module = new ImpostorModule();
        var play = Start(module, 4);
        var timing = new ActivityTiming();
        var impostor = play.Participants.Single(player => player.Role == ImpostorCatalog.ImpostorRole);
        module.Advance(play, Now, timing, new Random(7));
        foreach (var player in play.ActivePlayers)
        {
            play.Responses.Add(
                module.Accept(
                    play,
                    player,
                    new ActivityAction(null, null, "orbit", null),
                    Now,
                    Reverse(play)
                )
            );
        }

        module.Advance(play, Now, timing, new Random(7));
        module.Advance(play, Now, timing, new Random(7));
        foreach (var player in play.ActivePlayers)
        {
            var target = player.GuestSessionId == impostor.GuestSessionId
                ? play.ActivePlayers.First(item => item.GuestSessionId != impostor.GuestSessionId)
                : impostor;
            play.Responses.Add(
                module.Accept(
                    play,
                    player,
                    new ActivityAction(null, null, null, target.GuestSessionId.ToString("N")),
                    Now,
                    Reverse(play)
                )
            );
        }

        module.Advance(play, Now, timing, new Random(7));
        var view = (ImpostorPublicState)module.PublicView(play, Ids(play));

        Assert.Equal("civilians", view.Outcome);
        Assert.Equal(0, impostor.Score);
        Assert.All(
            play.Participants.Where(player => player.GuestSessionId != impostor.GuestSessionId),
            player => Assert.Equal(ActivityLimits.ImpostorCivilianScore, player.Score)
        );
    }

    private static TriviaQuestion CurrentTriviaQuestion(ActivityPlay play)
    {
        var deck = ActivityJson.Deserialize<TriviaDeck>(play.Session.SecretState);
        return deck.Questions[play.Session.CurrentRound - 1];
    }

    private static ActivityPlay Start(IActivityModule module, int playerCount)
    {
        var session = new ActivitySession(Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var participants = Enumerable
            .Range(0, playerCount)
            .Select(_ => new ActivityParticipant(Now, Guid.NewGuid(), session.Id, Guid.NewGuid()))
            .Cast<ActivityParticipant>()
            .ToList();
        var play = new ActivityPlay(session, participants, [], []);
        module.Start(play, Now, new ActivityTiming(), new Random(7));
        return play;
    }

    private static Dictionary<Guid, string> Ids(ActivityPlay play) =>
        play.Participants.ToDictionary(player => player.GuestSessionId, player => player.GuestSessionId.ToString("N"));

    private static Dictionary<string, Guid> Reverse(ActivityPlay play) =>
        play.Participants.ToDictionary(player => player.GuestSessionId.ToString("N"), player => player.GuestSessionId);
}

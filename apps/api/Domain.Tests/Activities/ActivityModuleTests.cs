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

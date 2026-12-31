using System.Text.Json;
using Application.Activities.Core;
using Application.Moderation.Core;
using Domain.Activities;

namespace Application.Tests.Activities;

public class ActivityServiceTests
{
    [Fact]
    public async Task Trivia_payload_hides_the_correct_answer_before_reveal()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        var snapshot = await harness.SnapshotFor(harness.Host);
        var json = ActivityTestHarness.Json(snapshot);
        var state = Assert.IsType<TriviaPublicState>(snapshot.PublicState);

        Assert.Null(state.CorrectIndex);
        Assert.Contains("\"correctIndex\":null", json.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(FixedTriviaSource.Questions[0].Prompt, state.Prompt);
        Assert.Equal(FixedTriviaSource.Questions[0].Options, state.Options);
        ActivityPayloadAssert.TriviaHidesAnswer(json, harness.CurrentTriviaQuestion().CorrectIndex);
    }

    [Fact]
    public async Task WouldYouRather_payload_hides_individual_votes_before_reveal()
    {
        var harness = await ActivityTestHarness.StartedAsync("would-you-rather", 2);
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest("a", null, null, null, null, null, null)
        );
        var snapshot = await harness.SnapshotFor(harness.Guest);
        var state = Assert.IsType<WouldYouRatherPublicState>(snapshot.PublicState);
        var json = ActivityTestHarness.Json(snapshot);

        Assert.Null(state.Votes);
        Assert.Null(state.VotesA);
        Assert.DoesNotContain("\"vote\":\"a\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(FixedWouldYouRatherSource.Prompts[0].Prompt, state.Prompt);
        Assert.Equal(FixedWouldYouRatherSource.Prompts[0].OptionA, state.OptionA);
        Assert.Equal(FixedWouldYouRatherSource.Prompts[0].OptionB, state.OptionB);
        ActivityPayloadAssert.WouldYouRatherHidesVotes(json, null);
    }

    [Fact]
    public async Task Impostor_client_does_not_receive_the_secret_word()
    {
        var harness = await ActivityTestHarness.StartedAsync("impostor", 4);
        var snapshots = new List<ActivitySnapshot>();
        foreach (var player in harness.Players)
        {
            snapshots.Add(await harness.SnapshotFor(player));
        }

        var impostor = snapshots.Single(snapshot =>
            Assert.IsType<ImpostorPrivateState>(snapshot.PrivateState).Role == ImpostorCatalog.ImpostorRole
        );
        var civilian = snapshots.First(snapshot =>
            Assert.IsType<ImpostorPrivateState>(snapshot.PrivateState).Role == ImpostorCatalog.CivilianRole
        );
        var word = Assert.IsType<ImpostorPrivateState>(civilian.PrivateState).Word;
        var impostorJson = ActivityTestHarness.Json(impostor);

        Assert.False(string.IsNullOrWhiteSpace(word));
        Assert.Null(Assert.IsType<ImpostorPrivateState>(impostor.PrivateState).Word);
        Assert.DoesNotContain(word!, impostorJson, StringComparison.OrdinalIgnoreCase);
        Assert.All(
            snapshots,
            snapshot => Assert.Null(Assert.IsType<ImpostorPublicState>(snapshot.PublicState).ImpostorPublicId)
        );
        ActivityPayloadAssert.ImpostorHidesSecrets(impostorJson, word!, true, false, false);
    }

    [Fact]
    public async Task Submit_rejects_client_supplied_identity_score_or_role()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);

        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            harness.Submit.ExecuteAsync(
                harness.Host.RawToken,
                harness.RoomPublicId,
                new SubmitActivityRequest(null, 1, null, null, harness.GuestPublicId, 999, "host")
            )
        );

        Assert.Contains("cannot set player identity, score, or role", error.Message);
    }

    [Fact]
    public async Task Trivia_scores_on_the_server_after_reveal()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        var before = await harness.SnapshotFor(harness.Host);
        var question = harness.CurrentTriviaQuestion();
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest(null, question.CorrectIndex, null, null, null, null, null)
        );
        await harness.Submit.ExecuteAsync(
            harness.Guest.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest(null, (question.CorrectIndex + 1) % 4, null, null, null, null, null)
        );
        var after = await harness.SnapshotFor(harness.Host);
        var hostScore = after.Players.Single(player => player.PublicId == harness.HostPublicId).Score;
        var guestScore = after.Players.Single(player => player.PublicId == harness.GuestPublicId).Score;

        Assert.Equal("revealing", after.Status);
        Assert.True(hostScore >= ActivityLimits.TriviaCorrectScore);
        Assert.Equal(0, guestScore);
        Assert.All(before.Players, player => Assert.Equal(0, player.Score));
    }

    [Fact]
    public async Task Reconnect_snapshot_restores_the_current_round()
    {
        var harness = await ActivityTestHarness.StartedAsync("would-you-rather", 2);
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest("b", null, null, null, null, null, null)
        );

        var snapshot = await harness.SnapshotFor(harness.Host);
        var privateState = Assert.IsType<WouldYouRatherPrivateState>(snapshot.PrivateState);

        Assert.Equal(1, snapshot.CurrentRound);
        Assert.Equal("voting", snapshot.Phase);
        Assert.Equal("b", privateState.Vote);
    }

    [Fact]
    public async Task Timer_advances_the_round_on_the_server()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        harness.Clock.Advance(ActivityLimits.TriviaAnswer + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        var snapshot = await harness.SnapshotFor(harness.Host);

        Assert.Equal("revealing", snapshot.Status);
        Assert.NotNull(Assert.IsType<TriviaPublicState>(snapshot.PublicState).CorrectIndex);

        harness.Clock.Advance(ActivityLimits.TriviaReveal + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        var discussion = await harness.SnapshotFor(harness.Host);

        Assert.Equal("discussion", discussion.Phase);
        Assert.NotNull(Assert.IsType<TriviaPublicState>(discussion.PublicState).CorrectIndex);
    }

    [Fact]
    public async Task Block_hides_the_other_player_from_the_activity_snapshot()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        await harness.Block.ExecuteAsync(
            harness.Host.RawToken,
            new ModerationTargetRequest(harness.GuestPublicId, harness.RoomPublicId)
        );

        var snapshot = await harness.SnapshotFor(harness.Host);

        Assert.DoesNotContain(
            snapshot.Players,
            player => player.PublicId == harness.GuestPublicId
        );
        Assert.Contains(snapshot.Players, player => player.PublicId == harness.HostPublicId);
    }

    [Fact]
    public async Task Impostor_vote_against_a_blocked_player_is_rejected()
    {
        var harness = await ActivityTestHarness.StartedAsync("impostor", 4);
        harness.Clock.Advance(ActivityLimits.ImpostorRoles + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        foreach (var player in harness.Players)
        {
            await harness.Submit.ExecuteAsync(
                player.RawToken,
                harness.RoomPublicId,
                new SubmitActivityRequest(null, null, "orbit", null, null, null, null)
            );
        }

        harness.Clock.Advance(ActivityLimits.ImpostorClue + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        harness.Clock.Advance(ActivityLimits.ImpostorDiscussion + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();

        await harness.Block.ExecuteAsync(
            harness.Host.RawToken,
            new ModerationTargetRequest(harness.GuestPublicId, harness.RoomPublicId)
        );

        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            harness.Submit.ExecuteAsync(
                harness.Host.RawToken,
                harness.RoomPublicId,
                new SubmitActivityRequest(null, null, null, harness.GuestPublicId, null, null, null)
            )
        );

        Assert.Contains("Vote target is not in this activity.", error.Message);
    }
}

using System.Text.Json;
using Application.Activities.Core;
using Domain.Activities;

namespace Application.Tests.Activities;

public class ActivityAuthorityTests
{
    [Fact]
    public async Task Trivia_payload_omits_the_stored_correct_index_and_other_answers()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        var question = harness.CurrentTriviaQuestion();
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest(null, question.CorrectIndex, null, null, null, null, null)
        );

        var guestJson = ActivityTestHarness.Json(await harness.SnapshotFor(harness.Guest));
        var hostJson = ActivityTestHarness.Json(await harness.SnapshotFor(harness.Host));
        var guest = ActivityPayloadAssert.Parse(guestJson);
        var host = ActivityPayloadAssert.Parse(hostJson);

        ActivityPayloadAssert.TriviaHidesAnswer(guestJson, question.CorrectIndex);
        ActivityPayloadAssert.TriviaHidesAnswer(hostJson, question.CorrectIndex);
        Assert.Equal(JsonValueKind.Null, guest.GetProperty("privateState").GetProperty("optionIndex").ValueKind);
        Assert.Equal(question.CorrectIndex, host.GetProperty("privateState").GetProperty("optionIndex").GetInt32());
        Assert.DoesNotContain(
            $"\"optionIndex\":{question.CorrectIndex}",
            ActivityPayloadAssert.Compact(guestJson),
            StringComparison.OrdinalIgnoreCase
        );
        ActivityPayloadAssert.ScoresAreZero(guest);
        ActivityPayloadAssert.ScoresAreZero(host);
        Assert.DoesNotContain(
            FixedTriviaSource.Questions[1].Prompt,
            guestJson,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain(
            FixedTriviaSource.Questions[1].Prompt,
            hostJson,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task WouldYouRather_payload_omits_another_players_vote()
    {
        var harness = await ActivityTestHarness.StartedAsync("would-you-rather", 2);
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest("a", null, null, null, null, null, null)
        );

        var guestJson = ActivityTestHarness.Json(await harness.SnapshotFor(harness.Guest));
        var hostJson = ActivityTestHarness.Json(await harness.SnapshotFor(harness.Host));

        ActivityPayloadAssert.WouldYouRatherHidesVotes(guestJson, null);
        ActivityPayloadAssert.WouldYouRatherHidesVotes(hostJson, "a");
        Assert.DoesNotContain("\"vote\":\"a\"", guestJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(
            FixedWouldYouRatherSource.Prompts[1].Prompt,
            guestJson,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Late_joiner_cannot_read_a_live_activity_snapshot()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        var late = await harness.OnboardAsync("Pax", "bunny");
        await harness.Join.ExecuteAsync(late.RawToken, harness.RoomPublicId);

        await Assert.ThrowsAsync<ActivityNotFoundException>(() => harness.SnapshotFor(late));
        var host = await harness.SnapshotFor(harness.Host);
        Assert.Equal(ActivityPhases.Answering, host.Phase);
    }

    [Fact]
    public async Task Impostor_payloads_hide_word_identity_clues_and_votes()
    {
        var harness = await ActivityTestHarness.StartedAsync("impostor", 4);
        var secret = harness.CurrentImpostorSecret();
        await AdvanceImpostorTo(harness, ActivityPhases.Clues);
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest(null, null, "orbit", null, null, null, null)
        );

        foreach (var player in harness.Players)
        {
            var snapshot = await harness.SnapshotFor(player);
            var json = ActivityTestHarness.Json(snapshot);
            var role = ActivityPayloadAssert.Parse(json).GetProperty("privateState").GetProperty("role").GetString();
            ActivityPayloadAssert.ImpostorHidesSecrets(
                json,
                secret.Word,
                role == ImpostorCatalog.ImpostorRole,
                false,
                false
            );
            if (player != harness.Host)
            {
                Assert.DoesNotContain("orbit", json, StringComparison.OrdinalIgnoreCase);
            }
        }

        foreach (var player in harness.Players.Skip(1))
        {
            await harness.Submit.ExecuteAsync(
                player.RawToken,
                harness.RoomPublicId,
                new SubmitActivityRequest(null, null, "orbit", null, null, null, null)
            );
        }

        await AdvanceImpostorTo(harness, ActivityPhases.Voting);
        var target = harness.PublicId(harness.Guest);
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest(null, null, null, target, null, null, null)
        );

        foreach (var player in harness.Players)
        {
            var snapshot = await harness.SnapshotFor(player);
            var json = ActivityTestHarness.Json(snapshot);
            var role = ActivityPayloadAssert.Parse(json).GetProperty("privateState").GetProperty("role").GetString();
            Assert.Equal(ActivityPhases.Voting, snapshot.Phase);
            ActivityPayloadAssert.ImpostorHidesSecrets(
                json,
                secret.Word,
                role == ImpostorCatalog.ImpostorRole,
                true,
                false
            );
        }
    }

    [Theory]
    [InlineData("trivia")]
    [InlineData("would-you-rather")]
    [InlineData("impostor")]
    public async Task Submit_rejects_client_supplied_score_or_role(string activity)
    {
        var playerCount = activity == "impostor" ? 4 : 2;
        var harness = await ActivityTestHarness.StartedAsync(activity, playerCount);
        if (activity == "impostor")
        {
            await AdvanceImpostorTo(harness, ActivityPhases.Clues);
        }

        var before = ActivityPayloadAssert.Parse(
            ActivityTestHarness.Json(await harness.SnapshotFor(harness.Host))
        );
        var request = activity switch
        {
            "trivia" => new SubmitActivityRequest(null, 0, null, null, null, 999, "host"),
            "would-you-rather" => new SubmitActivityRequest("a", null, null, null, null, 999, "host"),
            _ => new SubmitActivityRequest(null, null, "clue", null, null, 999, "impostor"),
        };

        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            harness.Submit.ExecuteAsync(harness.Host.RawToken, harness.RoomPublicId, request)
        );
        var after = ActivityPayloadAssert.Parse(
            ActivityTestHarness.Json(await harness.SnapshotFor(harness.Host))
        );

        Assert.Contains("cannot set player identity, score, or role", error.Message);
        ActivityPayloadAssert.ScoresAreZero(after);
        ActivityPayloadAssert.AssertPlayersHaveNoRole(after);
        Assert.Equal(
            before.GetProperty("privateState").GetRawText(),
            after.GetProperty("privateState").GetRawText()
        );
        Assert.All(harness.Sessions.Participants, participant => Assert.Equal(0, participant.Score));
    }

    [Theory]
    [InlineData("trivia")]
    [InlineData("would-you-rather")]
    [InlineData("impostor")]
    public async Task Submit_as_another_player_is_rejected_and_does_not_record_their_action(
        string activity
    )
    {
        var playerCount = activity == "impostor" ? 4 : 2;
        var harness = await ActivityTestHarness.StartedAsync(activity, playerCount);
        if (activity == "impostor")
        {
            await AdvanceImpostorTo(harness, ActivityPhases.Clues);
        }

        var request = activity switch
        {
            "trivia" => new SubmitActivityRequest(
                null,
                0,
                null,
                null,
                harness.GuestPublicId,
                null,
                null
            ),
            "would-you-rather" => new SubmitActivityRequest(
                "a",
                null,
                null,
                null,
                harness.GuestPublicId,
                null,
                null
            ),
            _ => new SubmitActivityRequest(
                null,
                null,
                "clue",
                null,
                harness.GuestPublicId,
                null,
                null
            ),
        };

        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            harness.Submit.ExecuteAsync(harness.Host.RawToken, harness.RoomPublicId, request)
        );
        var guest = await harness.SnapshotFor(harness.Guest);
        var host = await harness.SnapshotFor(harness.Host);

        Assert.Contains("cannot set player identity, score, or role", error.Message);
        Assert.False(guest.Players.Single(player => player.PublicId == harness.GuestPublicId).Submitted);
        Assert.False(host.Players.Single(player => player.PublicId == harness.HostPublicId).Submitted);
        Assert.Empty(harness.Sessions.Responses);
    }

    [Fact]
    public async Task Trivia_score_stays_zero_until_the_server_reveals()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        var question = harness.CurrentTriviaQuestion();
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest(null, question.CorrectIndex, null, null, null, null, null)
        );
        var mid = await harness.SnapshotFor(harness.Host);

        Assert.Equal(ActivityPhases.Answering, mid.Phase);
        Assert.All(mid.Players, player => Assert.Equal(0, player.Score));
        Assert.All(harness.Sessions.Participants, participant => Assert.Equal(0, participant.Score));
    }

    [Fact]
    public async Task Impostor_scores_only_after_the_server_reveals()
    {
        var harness = await ActivityTestHarness.StartedAsync("impostor", 4);
        var secret = harness.CurrentImpostorSecret();
        var impostorPublicId = harness
            .Players.Select(harness.PublicId)
            .Single(publicId =>
                harness.Guests.Sessions.Single(session => session.PublicId == publicId).Id
                == secret.ImpostorGuestSessionId
            );

        await AdvanceImpostorTo(harness, ActivityPhases.Clues);
        foreach (var player in harness.Players)
        {
            await harness.Submit.ExecuteAsync(
                player.RawToken,
                harness.RoomPublicId,
                new SubmitActivityRequest(null, null, "clue", null, null, null, null)
            );
        }

        await AdvanceImpostorTo(harness, ActivityPhases.Voting);
        foreach (var player in harness.Players)
        {
            var target = harness.PublicId(player) == impostorPublicId
                ? harness.Players.Select(harness.PublicId).First(id => id != impostorPublicId)
                : impostorPublicId;
            await harness.Submit.ExecuteAsync(
                player.RawToken,
                harness.RoomPublicId,
                new SubmitActivityRequest(null, null, null, target, null, null, null)
            );
        }

        var snapshot = await harness.SnapshotFor(harness.Host);
        Assert.Equal(ActivityPhases.Revealing, snapshot.Phase);
        Assert.Equal(
            "civilians",
            Assert.IsType<ImpostorPublicState>(snapshot.PublicState).Outcome
        );
        foreach (var player in snapshot.Players)
        {
            if (player.PublicId == impostorPublicId)
            {
                Assert.Equal(0, player.Score);
            }
            else
            {
                Assert.Equal(ActivityLimits.ImpostorCivilianScore, player.Score);
            }
        }
    }

    [Fact]
    public async Task WouldYouRather_timer_reveals_votes_on_the_server()
    {
        var harness = await ActivityTestHarness.StartedAsync("would-you-rather", 2);
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest("b", null, null, null, null, null, null)
        );
        harness.Clock.Advance(ActivityLimits.WouldYouRatherVote + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        var snapshot = await harness.SnapshotFor(harness.Guest);
        var state = Assert.IsType<WouldYouRatherPublicState>(snapshot.PublicState);

        Assert.Equal("revealing", snapshot.Status);
        Assert.Equal(1, state.VotesB);
        Assert.NotNull(state.Votes);
    }

    [Fact]
    public async Task Impostor_timer_advances_phases_on_the_server()
    {
        var harness = await ActivityTestHarness.StartedAsync("impostor", 4);
        var secret = harness.CurrentImpostorSecret();

        harness.Clock.Advance(ActivityLimits.ImpostorRoles + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        var clues = await harness.SnapshotFor(harness.Host);
        Assert.Equal(ActivityPhases.Clues, clues.Phase);
        ActivityPayloadAssert.ImpostorHidesSecrets(
            ActivityTestHarness.Json(clues),
            secret.Word,
            Assert.IsType<ImpostorPrivateState>(clues.PrivateState).Role == ImpostorCatalog.ImpostorRole,
            false,
            false
        );

        harness.Clock.Advance(ActivityLimits.ImpostorClue + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        Assert.Equal(ActivityPhases.Discussion, (await harness.SnapshotFor(harness.Host)).Phase);

        harness.Clock.Advance(ActivityLimits.ImpostorDiscussion + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        var voting = await harness.SnapshotFor(harness.Host);
        Assert.Equal(ActivityPhases.Voting, voting.Phase);
        Assert.Null(Assert.IsType<ImpostorPublicState>(voting.PublicState).ImpostorPublicId);

        harness.Clock.Advance(ActivityLimits.ImpostorVote + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();
        var revealed = await harness.SnapshotFor(harness.Host);
        var publicState = Assert.IsType<ImpostorPublicState>(revealed.PublicState);
        Assert.Equal(ActivityPhases.Revealing, revealed.Phase);
        Assert.Equal(secret.Word, publicState.Word);
        Assert.False(string.IsNullOrWhiteSpace(publicState.ImpostorPublicId));
    }

    [Fact]
    public async Task Reconnect_snapshot_catches_up_expired_impostor_phases()
    {
        var harness = await ActivityTestHarness.StartedAsync("impostor", 4);
        harness.Clock.Advance(
            ActivityLimits.ImpostorRoles
                + ActivityLimits.ImpostorClue
                + ActivityLimits.ImpostorDiscussion
                + TimeSpan.FromSeconds(1)
        );

        var snapshot = await harness.SnapshotFor(harness.Host);

        Assert.Equal(ActivityPhases.Voting, snapshot.Phase);
        Assert.Null(Assert.IsType<ImpostorPublicState>(snapshot.PublicState).ImpostorPublicId);
        Assert.Null(Assert.IsType<ImpostorPublicState>(snapshot.PublicState).Word);
    }

    [Fact]
    public async Task Trivia_submit_after_the_server_timer_is_rejected()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        harness.Clock.Advance(ActivityLimits.TriviaAnswer + TimeSpan.FromSeconds(1));
        await harness.Advance.ExecuteAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Submit.ExecuteAsync(
                harness.Host.RawToken,
                harness.RoomPublicId,
                new SubmitActivityRequest(null, 0, null, null, null, null, null)
            )
        );

        Assert.Contains("not accepting", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(harness.Sessions.Responses);
    }

    [Fact]
    public async Task Trivia_reconnect_snapshot_restores_the_answer_and_hides_the_correct_index()
    {
        var harness = await ActivityTestHarness.StartedAsync("trivia", 2);
        var question = harness.CurrentTriviaQuestion();
        await harness.Submit.ExecuteAsync(
            harness.Host.RawToken,
            harness.RoomPublicId,
            new SubmitActivityRequest(null, 0, null, null, null, null, null)
        );

        var snapshot = await harness.SnapshotFor(harness.Host);
        var json = ActivityTestHarness.Json(snapshot);

        Assert.Equal(1, snapshot.CurrentRound);
        Assert.Equal(ActivityPhases.Answering, snapshot.Phase);
        Assert.Equal(0, Assert.IsType<TriviaPrivateState>(snapshot.PrivateState).OptionIndex);
        ActivityPayloadAssert.TriviaHidesAnswer(json, question.CorrectIndex);
    }

    [Fact]
    public async Task Impostor_reconnect_snapshot_restores_role_without_leaking_secrets()
    {
        var harness = await ActivityTestHarness.StartedAsync("impostor", 4);
        var secret = harness.CurrentImpostorSecret();

        foreach (var player in harness.Players)
        {
            var snapshot = await harness.SnapshotFor(player);
            var json = ActivityTestHarness.Json(snapshot);
            var privateState = Assert.IsType<ImpostorPrivateState>(snapshot.PrivateState);
            var isImpostor = privateState.Role == ImpostorCatalog.ImpostorRole;

            Assert.Equal(1, snapshot.CurrentRound);
            Assert.Equal(ActivityPhases.Roles, snapshot.Phase);
            ActivityPayloadAssert.ImpostorHidesSecrets(json, secret.Word, isImpostor, false, false);
            if (!isImpostor)
            {
                Assert.Equal(secret.Word, privateState.Word);
            }
        }
    }

    private static async Task AdvanceImpostorTo(ActivityTestHarness harness, string phase)
    {
        while ((await harness.SnapshotFor(harness.Host)).Phase != phase)
        {
            var current = (await harness.SnapshotFor(harness.Host)).Phase;
            var wait = current switch
            {
                ActivityPhases.Roles => ActivityLimits.ImpostorRoles,
                ActivityPhases.Clues => ActivityLimits.ImpostorClue,
                ActivityPhases.Discussion => ActivityLimits.ImpostorDiscussion,
                ActivityPhases.Voting => ActivityLimits.ImpostorVote,
                _ => throw new InvalidOperationException($"Cannot advance impostor from {current}."),
            };
            harness.Clock.Advance(wait + TimeSpan.FromSeconds(1));
            await harness.Advance.ExecuteAsync();
        }
    }
}

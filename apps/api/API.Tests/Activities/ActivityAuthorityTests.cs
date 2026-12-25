using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Activities.Core;
using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Activities;
using Domain.Rooms;
using Microsoft.Extensions.DependencyInjection;

namespace API.Tests.Activities;

public class ActivityAuthorityTests : IAsyncLifetime
{
    private GuestSessionApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory();
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Trivia_http_payload_omits_the_stored_correct_index()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, [guest], "trivia");
        var question = await CurrentTriviaQuestionAsync(room);
        await SubmitAsync(host, room, new { optionIndex = question.CorrectIndex });

        var hostBody = await ReadAsync(host, room);
        var guestBody = await ReadAsync(guest, room);

        AssertTriviaHidesAnswer(hostBody, question.CorrectIndex);
        AssertTriviaHidesAnswer(guestBody, question.CorrectIndex);
        using var hostDoc = JsonDocument.Parse(hostBody);
        using var guestDoc = JsonDocument.Parse(guestBody);
        Assert.Equal(
            question.CorrectIndex,
            hostDoc.RootElement.GetProperty("privateState").GetProperty("optionIndex").GetInt32()
        );
        Assert.Equal(
            JsonValueKind.Null,
            guestDoc.RootElement.GetProperty("privateState").GetProperty("optionIndex").ValueKind
        );
        Assert.DoesNotContain(
            $"\"optionIndex\":{question.CorrectIndex}",
            Compact(guestBody),
            StringComparison.OrdinalIgnoreCase
        );
        AssertScoresAreZero(hostDoc.RootElement);
        AssertScoresAreZero(guestDoc.RootElement);
    }

    [Fact]
    public async Task WouldYouRather_http_payload_omits_another_players_vote()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, [guest], "would-you-rather");
        await SubmitAsync(host, room, new { vote = "a" });

        var guestBody = await ReadAsync(guest, room);
        var hostBody = await ReadAsync(host, room);
        using var guestDoc = JsonDocument.Parse(guestBody);
        using var hostDoc = JsonDocument.Parse(hostBody);

        AssertWouldYouRatherHidesVotes(guestDoc.RootElement, null);
        AssertWouldYouRatherHidesVotes(hostDoc.RootElement, "a");
        Assert.DoesNotContain("\"vote\":\"a\"", guestBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Impostor_http_payloads_hide_word_identity_clues_and_votes()
    {
        var players = await OnboardManyAsync();
        var room = await CreateAndStartAsync(players[0], players.Skip(1), "impostor");
        var secret = await CurrentImpostorSecretAsync(room);
        await AdvanceClockAsync(TimeSpan.FromSeconds(31));

        await SubmitAsync(players[0], room, new { clue = "orbit" });
        foreach (var player in players)
        {
            var body = await ReadAsync(player, room);
            using var document = JsonDocument.Parse(body);
            var role = document.RootElement.GetProperty("privateState").GetProperty("role").GetString();
            AssertImpostorHidesSecrets(document.RootElement, body, secret.Word, role == "impostor", false, false);
            if (player != players[0])
            {
                Assert.DoesNotContain("orbit", body, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Theory]
    [InlineData("trivia")]
    [InlineData("would-you-rather")]
    [InlineData("impostor")]
    public async Task Submit_rejects_client_supplied_identity_score_or_role(string activity)
    {
        var players = activity == "impostor" ? await OnboardManyAsync() : [await OnboardAsync("Maple", "fox"), await OnboardAsync("Otto", "moon")];
        var room = await CreateAndStartAsync(players[0], players.Skip(1), activity);
        if (activity == "impostor")
        {
            await AdvanceClockAsync(TimeSpan.FromSeconds(31));
        }

        var guestProfile = await players[1].Client.GetFromJsonAsync<GuestProfile>("/api/guest/session");
        var payload = activity switch
        {
            "trivia" => $$"""{"optionIndex":0,"guestPublicId":"{{guestProfile!.PublicId}}","score":999,"role":"host"}""",
            "would-you-rather" => $$"""{"vote":"a","guestPublicId":"{{guestProfile!.PublicId}}","score":999,"role":"host"}""",
            _ => $$"""{"clue":"orbit","guestPublicId":"{{guestProfile!.PublicId}}","score":999,"role":"impostor"}""",
        };
        var response = await players[0].Client.PostAsync(
            $"/api/rooms/{room}/activity/actions",
            new StringContent(payload, Encoding.UTF8, "application/json")
        );
        var body = await ReadAsync(players[0], room);
        using var document = JsonDocument.Parse(body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertScoresAreZero(document.RootElement);
        AssertPlayersHaveNoRole(document.RootElement);
        Assert.All(
            document.RootElement.GetProperty("players").EnumerateArray(),
            player => Assert.False(player.GetProperty("submitted").GetBoolean())
        );
    }

    [Fact]
    public async Task Trivia_scores_and_timer_are_decided_on_the_server()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, [guest], "trivia");
        var question = await CurrentTriviaQuestionAsync(room);
        await SubmitAsync(host, room, new { optionIndex = question.CorrectIndex });
        var mid = await ReadAsync(host, room);
        using (var midDoc = JsonDocument.Parse(mid))
        {
            Assert.Equal("answering", midDoc.RootElement.GetProperty("phase").GetString());
            AssertScoresAreZero(midDoc.RootElement);
        }

        await SubmitAsync(guest, room, new { optionIndex = (question.CorrectIndex + 1) % 4 });
        var revealed = await ReadAsync(host, room);
        using var revealedDoc = JsonDocument.Parse(revealed);
        var hostProfile = await host.Client.GetFromJsonAsync<GuestProfile>("/api/guest/session");
        var guestProfile = await guest.Client.GetFromJsonAsync<GuestProfile>("/api/guest/session");
        var hostScore = ScoreOf(revealedDoc.RootElement, hostProfile!.PublicId);
        var guestScore = ScoreOf(revealedDoc.RootElement, guestProfile!.PublicId);

        Assert.Equal("revealing", revealedDoc.RootElement.GetProperty("status").GetString());
        Assert.Equal(
            question.CorrectIndex,
            revealedDoc.RootElement.GetProperty("publicState").GetProperty("correctIndex").GetInt32()
        );
        Assert.True(hostScore >= ActivityLimits.TriviaCorrectScore);
        Assert.Equal(0, guestScore);

        var timedHost = await OnboardAsync("Pax", "bunny");
        var timedGuest = await OnboardAsync("Rio", "bear");
        var timedRoom = await CreateAndStartAsync(timedHost, [timedGuest], "trivia");
        await AdvanceClockAsync(ActivityLimits.TriviaAnswer + TimeSpan.FromSeconds(1));
        var timed = await ReadAsync(timedHost, timedRoom);
        using var timedDoc = JsonDocument.Parse(timed);
        Assert.Equal("revealing", timedDoc.RootElement.GetProperty("status").GetString());
        Assert.NotEqual(
            JsonValueKind.Null,
            timedDoc.RootElement.GetProperty("publicState").GetProperty("correctIndex").ValueKind
        );
    }

    [Fact]
    public async Task WouldYouRather_and_impostor_timers_advance_on_the_server()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var wyrRoom = await CreateAndStartAsync(host, [guest], "would-you-rather");
        await SubmitAsync(host, wyrRoom, new { vote = "b" });
        await AdvanceClockAsync(ActivityLimits.WouldYouRatherVote + TimeSpan.FromSeconds(1));
        var wyr = await ReadAsync(guest, wyrRoom);
        using var wyrDoc = JsonDocument.Parse(wyr);
        Assert.Equal("revealing", wyrDoc.RootElement.GetProperty("status").GetString());
        Assert.Equal(1, wyrDoc.RootElement.GetProperty("publicState").GetProperty("votesB").GetInt32());

        var players = await OnboardManyAsync();
        var impostorRoom = await CreateAndStartAsync(players[0], players.Skip(1), "impostor");
        var secret = await CurrentImpostorSecretAsync(impostorRoom);
        await AdvanceClockAsync(TimeSpan.FromSeconds(31));
        var clues = await ReadAsync(players[0], impostorRoom);
        using var cluesDoc = JsonDocument.Parse(clues);
        Assert.Equal("clues", cluesDoc.RootElement.GetProperty("phase").GetString());
        Assert.Equal(
            JsonValueKind.Null,
            cluesDoc.RootElement.GetProperty("publicState").GetProperty("word").ValueKind
        );

        await AdvanceClockAsync(ActivityLimits.ImpostorClue + TimeSpan.FromSeconds(1));
        var discussion = await ReadAsync(players[0], impostorRoom);
        using (var discussionDoc = JsonDocument.Parse(discussion))
        {
            Assert.Equal("discussion", discussionDoc.RootElement.GetProperty("phase").GetString());
        }

        await AdvanceClockAsync(ActivityLimits.ImpostorDiscussion + TimeSpan.FromSeconds(1));
        var voting = await ReadAsync(players[0], impostorRoom);
        using (var votingDoc = JsonDocument.Parse(voting))
        {
            Assert.Equal("voting", votingDoc.RootElement.GetProperty("phase").GetString());
            Assert.Equal(
                JsonValueKind.Null,
                votingDoc.RootElement.GetProperty("publicState").GetProperty("votes").ValueKind
            );
        }

        await AdvanceClockAsync(ActivityLimits.ImpostorVote + TimeSpan.FromSeconds(1));
        var revealed = await ReadAsync(players[0], impostorRoom);
        using var revealedDoc = JsonDocument.Parse(revealed);
        Assert.Equal("revealing", revealedDoc.RootElement.GetProperty("phase").GetString());
        Assert.Equal(secret.Word, revealedDoc.RootElement.GetProperty("publicState").GetProperty("word").GetString());
        Assert.False(
            string.IsNullOrWhiteSpace(
                revealedDoc.RootElement.GetProperty("publicState").GetProperty("impostorPublicId").GetString()
            )
        );
    }

    [Fact]
    public async Task Reconnect_snapshot_restores_the_current_round_for_each_game()
    {
        var triviaHost = await OnboardAsync("Maple", "fox");
        var triviaGuest = await OnboardAsync("Otto", "moon");
        var triviaRoom = await CreateAndStartAsync(triviaHost, [triviaGuest], "trivia");
        var question = await CurrentTriviaQuestionAsync(triviaRoom);
        await SubmitAsync(triviaHost, triviaRoom, new { optionIndex = 0 });
        var trivia = await ReadAsync(triviaHost, triviaRoom);
        using var triviaDoc = JsonDocument.Parse(trivia);
        Assert.Equal(1, triviaDoc.RootElement.GetProperty("currentRound").GetInt32());
        Assert.Equal("answering", triviaDoc.RootElement.GetProperty("phase").GetString());
        Assert.Equal(0, triviaDoc.RootElement.GetProperty("privateState").GetProperty("optionIndex").GetInt32());
        AssertTriviaHidesAnswer(trivia, question.CorrectIndex);

        var late = await OnboardAsync("Late", "fox");
        var joined = await late.Client.PostAsync($"/api/rooms/{triviaRoom}/join", null);
        var lateRead = await late.Client.GetAsync($"/api/rooms/{triviaRoom}/activity");
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, lateRead.StatusCode);

        var wyrHost = await OnboardAsync("Pax", "bunny");
        var wyrGuest = await OnboardAsync("Rio", "bear");
        var wyrRoom = await CreateAndStartAsync(wyrHost, [wyrGuest], "would-you-rather");
        await SubmitAsync(wyrHost, wyrRoom, new { vote = "b" });
        var wyr = await ReadAsync(wyrHost, wyrRoom);
        using var wyrDoc = JsonDocument.Parse(wyr);
        Assert.Equal(1, wyrDoc.RootElement.GetProperty("currentRound").GetInt32());
        Assert.Equal("voting", wyrDoc.RootElement.GetProperty("phase").GetString());
        Assert.Equal("b", wyrDoc.RootElement.GetProperty("privateState").GetProperty("vote").GetString());
        AssertWouldYouRatherHidesVotes(wyrDoc.RootElement, "b");

        var players = await OnboardManyAsync();
        var impostorRoom = await CreateAndStartAsync(players[0], players.Skip(1), "impostor");
        var secret = await CurrentImpostorSecretAsync(impostorRoom);
        foreach (var player in players)
        {
            var body = await ReadAsync(player, impostorRoom);
            using var document = JsonDocument.Parse(body);
            var role = document.RootElement.GetProperty("privateState").GetProperty("role").GetString();
            Assert.Equal(1, document.RootElement.GetProperty("currentRound").GetInt32());
            Assert.Equal("roles", document.RootElement.GetProperty("phase").GetString());
            AssertImpostorHidesSecrets(document.RootElement, body, secret.Word, role == "impostor", false, false);
        }
    }

    private async Task<TriviaQuestion> CurrentTriviaQuestionAsync(string roomPublicId)
    {
        var (session, _) = await LoadAsync(roomPublicId);
        var deck = ActivityJson.Deserialize<TriviaDeck>(session.SecretState);
        return deck.Questions[session.CurrentRound - 1];
    }

    private async Task<ImpostorSecretState> CurrentImpostorSecretAsync(string roomPublicId)
    {
        var (session, rounds) = await LoadAsync(roomPublicId);
        var round = rounds.Single(item => item.RoundNumber == session.CurrentRound);
        return ActivityJson.Deserialize<ImpostorSecretState>(round.SecretState);
    }

    private async Task<(ActivitySession Session, IReadOnlyList<ActivityRound> Rounds)> LoadAsync(
        string roomPublicId
    )
    {
        using var scope = _factory.Services.CreateScope();
        var rooms = scope.ServiceProvider.GetRequiredService<IRoomStore>();
        var sessions = scope.ServiceProvider.GetRequiredService<IActivitySessionStore>();
        var room = await rooms.GetByPublicIdAsync(roomPublicId);
        Assert.NotNull(room);
        var session =
            await sessions.GetOpenByRoomIdAsync(room.Id) ?? await sessions.GetByRoomIdAsync(room.Id);
        Assert.NotNull(session);
        var rounds = await sessions.ListRoundsAsync(session.Id);
        return (session, rounds);
    }

    private async Task AdvanceClockAsync(TimeSpan duration)
    {
        _factory.Clock.Advance(duration);
        await Task.CompletedTask;
    }

    private static async Task SubmitAsync(GuestClient guest, string room, object body)
    {
        var response = await guest.Client.PostAsync(
            $"/api/rooms/{room}/activity/actions",
            JsonBody(body)
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<string> ReadAsync(GuestClient guest, string room)
    {
        var response = await guest.Client.GetAsync($"/api/rooms/{room}/activity");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return body;
    }

    private async Task<string> CreateAndStartAsync(
        GuestClient host,
        IEnumerable<GuestClient> guests,
        string activity
    )
    {
        var room = await CreateRoomAsync(host);
        foreach (var guest in guests)
        {
            var joined = await guest.Client.PostAsync($"/api/rooms/{room}/join", null);
            Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        }

        var started = await host.Client.PostAsync(
            $"/api/rooms/{room}/activity/start",
            JsonBody(new StartActivityRequest(activity))
        );
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return room;
    }

    private static async Task<string> CreateRoomAsync(GuestClient host)
    {
        var response = await host.Client.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest("Game night", "public", 8))
        );
        var created = await response.Content.ReadFromJsonAsync<CreatedRoom>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return created!.PublicId;
    }

    private async Task<GuestClient[]> OnboardManyAsync() =>
        [
            await OnboardAsync("Maple", "fox"),
            await OnboardAsync("Otto", "moon"),
            await OnboardAsync("Pax", "bunny"),
            await OnboardAsync("Rio", "bear"),
        ];

    private async Task<GuestClient> OnboardAsync(string nickname, string avatarId)
    {
        var client = _factory.CreateClient();
        var csrfResponse = await client.GetAsync("/api/guest/csrf");
        var csrf = JsonSerializer.Deserialize<GuestCsrfToken>(
            await csrfResponse.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        Assert.NotNull(csrf);
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, csrf.Token);
        await client.PostAsync("/api/guest/create-session", null);
        await client.PostAsync("/api/guest/attest-age", null);
        var profile = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate(nickname, avatarId))
        );
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        return new GuestClient(client);
    }

    private static StringContent JsonBody(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    private static string Compact(string json) => json.Replace(" ", "", StringComparison.Ordinal);

    private static void AssertTriviaHidesAnswer(string json, int correctIndex)
    {
        using var document = JsonDocument.Parse(json);
        var publicState = document.RootElement.GetProperty("publicState");
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("correctIndex").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("answers").ValueKind);
        Assert.DoesNotContain(
            $"\"correctIndex\":{correctIndex}",
            Compact(json),
            StringComparison.OrdinalIgnoreCase
        );
        Assert.DoesNotContain("guestSessionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secretState", json, StringComparison.OrdinalIgnoreCase);
        AssertPlayersHaveNoRole(document.RootElement);
        Assert.DoesNotContain(
            TriviaCatalog.Questions.Select(item => item.Prompt).First(prompt =>
                prompt != document.RootElement.GetProperty("publicState").GetProperty("prompt").GetString()
            ),
            json,
            StringComparison.Ordinal
        );
    }

    private static void AssertWouldYouRatherHidesVotes(JsonElement snapshot, string? allowedPrivateVote)
    {
        var publicState = snapshot.GetProperty("publicState");
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votes").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votesA").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votesB").ValueKind);
        var privateVote = snapshot.GetProperty("privateState").GetProperty("vote");
        if (allowedPrivateVote is null)
        {
            Assert.Equal(JsonValueKind.Null, privateVote.ValueKind);
        }
        else
        {
            Assert.Equal(allowedPrivateVote, privateVote.GetString());
        }

        AssertPlayersHaveNoRole(snapshot);
    }

    private static void AssertImpostorHidesSecrets(
        JsonElement snapshot,
        string json,
        string word,
        bool viewerIsImpostor,
        bool cluesRevealed,
        bool votesRevealed
    )
    {
        var publicState = snapshot.GetProperty("publicState");
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("impostorPublicId").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("word").ValueKind);
        if (!cluesRevealed)
        {
            Assert.Equal(JsonValueKind.Null, publicState.GetProperty("clues").ValueKind);
        }

        if (!votesRevealed)
        {
            Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votes").ValueKind);
        }

        if (viewerIsImpostor)
        {
            Assert.Equal(
                JsonValueKind.Null,
                snapshot.GetProperty("privateState").GetProperty("word").ValueKind
            );
            Assert.DoesNotContain(word, json, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain(word, publicState.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var category = publicState.GetProperty("category").GetString();
        Assert.False(string.IsNullOrWhiteSpace(category));
        foreach (var candidate in ImpostorCatalog.WordsInCategory(category!))
        {
            Assert.DoesNotContain(
                candidate,
                publicState.GetRawText(),
                StringComparison.OrdinalIgnoreCase
            );
            if (viewerIsImpostor)
            {
                Assert.DoesNotContain(candidate, json, StringComparison.OrdinalIgnoreCase);
            }
        }

        AssertPlayersHaveNoRole(snapshot);
    }

    private static void AssertPlayersHaveNoRole(JsonElement snapshot)
    {
        foreach (var player in snapshot.GetProperty("players").EnumerateArray())
        {
            Assert.False(player.TryGetProperty("role", out _));
        }
    }

    private static void AssertScoresAreZero(JsonElement snapshot)
    {
        foreach (var player in snapshot.GetProperty("players").EnumerateArray())
        {
            Assert.Equal(0, player.GetProperty("score").GetInt32());
        }
    }

    private static int ScoreOf(JsonElement snapshot, string publicId) =>
        snapshot
            .GetProperty("players")
            .EnumerateArray()
            .Single(player => player.GetProperty("publicId").GetString() == publicId)
            .GetProperty("score")
            .GetInt32();

    private sealed record GuestClient(HttpClient Client);
}

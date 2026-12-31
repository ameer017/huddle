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

public class HiddenStateRegressionTests : IAsyncLifetime
{
    private GuestSessionApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory();
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Trivia_http_snapshot_omits_the_correct_answer_before_reveal()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, [guest], "trivia");
        var question = await CurrentTriviaQuestionAsync(room);

        var hostBody = await ReadAsync(host, room);
        var guestBody = await ReadAsync(guest, room);

        AssertHiddenTrivia(hostBody, question.CorrectIndex);
        AssertHiddenTrivia(guestBody, question.CorrectIndex);
        using var hostDocument = JsonDocument.Parse(hostBody);
        using var guestDocument = JsonDocument.Parse(guestBody);
        Assert.Equal(
            JsonValueKind.Null,
            hostDocument.RootElement.GetProperty("privateState").GetProperty("optionIndex").ValueKind
        );
        Assert.Equal(
            JsonValueKind.Null,
            guestDocument.RootElement.GetProperty("privateState").GetProperty("optionIndex").ValueKind
        );
    }

    [Fact]
    public async Task WouldYouRather_http_snapshot_omits_another_players_vote_before_reveal()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, [guest], "would-you-rather");
        await SubmitAsync(host, room, new { vote = "a" });

        var guestBody = await ReadAsync(guest, room);
        var hostBody = await ReadAsync(host, room);
        using var document = JsonDocument.Parse(guestBody);
        using var hostDocument = JsonDocument.Parse(hostBody);
        var publicState = document.RootElement.GetProperty("publicState");

        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votes").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votesA").ValueKind);
        Assert.Equal(JsonValueKind.Null, publicState.GetProperty("votesB").ValueKind);
        Assert.DoesNotContain("\"vote\":\"a\"", Compact(guestBody), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secretState", guestBody, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            "a",
            hostDocument.RootElement.GetProperty("privateState").GetProperty("vote").GetString()
        );
        Assert.Equal(
            JsonValueKind.Null,
            document.RootElement.GetProperty("privateState").GetProperty("vote").ValueKind
        );
    }

    [Fact]
    public async Task Impostor_http_snapshot_omits_the_secret_word_from_the_impostor()
    {
        var players = new[]
        {
            await OnboardAsync("Maple", "fox"),
            await OnboardAsync("Otto", "moon"),
        };
        var room = await CreateAndStartAsync(players[0], players.Skip(1), "impostor");
        var secret = await CurrentImpostorSecretAsync(room);

        foreach (var player in players)
        {
            var body = await ReadAsync(player, room);
            using var document = JsonDocument.Parse(body);
            var role = document.RootElement.GetProperty("privateState").GetProperty("role").GetString();
            var publicState = document.RootElement.GetProperty("publicState");

            Assert.Equal(JsonValueKind.Null, publicState.GetProperty("word").ValueKind);
            Assert.Equal(JsonValueKind.Null, publicState.GetProperty("impostorPublicId").ValueKind);
            Assert.DoesNotContain(secret.Word, publicState.GetRawText(), StringComparison.OrdinalIgnoreCase);
            if (role == ImpostorCatalog.ImpostorRole)
            {
                Assert.Equal(
                    JsonValueKind.Null,
                    document.RootElement.GetProperty("privateState").GetProperty("word").ValueKind
                );
                Assert.DoesNotContain(secret.Word, body, StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                Assert.Equal(
                    secret.Word,
                    document.RootElement.GetProperty("privateState").GetProperty("word").GetString()
                );
            }
        }
    }

    private async Task<TriviaQuestion> CurrentTriviaQuestionAsync(string roomPublicId)
    {
        var session = await LoadSessionAsync(roomPublicId);
        var deck = ActivityJson.Deserialize<TriviaDeck>(session.SecretState);
        return deck.Questions[session.CurrentRound - 1];
    }

    private async Task<ImpostorSecretState> CurrentImpostorSecretAsync(string roomPublicId)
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
        var round = rounds.Single(item => item.RoundNumber == session.CurrentRound);
        return ActivityJson.Deserialize<ImpostorSecretState>(round.SecretState);
    }

    private async Task<ActivitySession> LoadSessionAsync(string roomPublicId)
    {
        using var scope = _factory.Services.CreateScope();
        var rooms = scope.ServiceProvider.GetRequiredService<IRoomStore>();
        var sessions = scope.ServiceProvider.GetRequiredService<IActivitySessionStore>();
        var room = await rooms.GetByPublicIdAsync(roomPublicId);
        Assert.NotNull(room);
        var session =
            await sessions.GetOpenByRoomIdAsync(room.Id) ?? await sessions.GetByRoomIdAsync(room.Id);
        Assert.NotNull(session);
        return session;
    }

    private static void AssertHiddenTrivia(string json, int correctIndex)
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
        Assert.DoesNotContain("secretState", json, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> CreateAndStartAsync(
        GuestClient host,
        IEnumerable<GuestClient> guests,
        string activity
    )
    {
        var created = await host.Client.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest("Game night", "public", 8))
        );
        var room = await created.Content.ReadFromJsonAsync<CreatedRoom>();
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.NotNull(room);
        foreach (var guest in guests)
        {
            var joined = await guest.Client.PostAsync($"/api/rooms/{room.PublicId}/join", null);
            Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        }

        var started = await host.Client.PostAsync(
            $"/api/rooms/{room.PublicId}/activity/start",
            JsonBody(new StartActivityRequest(activity))
        );
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return room.PublicId;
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

    private sealed record GuestClient(HttpClient Client);
}

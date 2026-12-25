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
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.Tests.Activities;

public class ActivityHubTests : IAsyncLifetime
{
    private GuestSessionApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory();
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Non_member_cannot_join_or_read_activity_state()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var stranger = await OnboardAsync("Rio", "bear");
        var room = await CreateAndStartAsync(host, [guest], "trivia");
        await using var outsider = await ConnectAsync(stranger);

        var error = await Assert.ThrowsAsync<HubException>(() =>
            outsider.InvokeAsync<JsonElement>("GetSnapshot", room)
        );

        Assert.Contains("Room was not found.", error.Message);
    }

    [Fact]
    public async Task GetSnapshot_after_reconnect_restores_the_filtered_current_round()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, [guest], "would-you-rather");
        await using (var hostHub = await ConnectAsync(host))
        {
            await hostHub.InvokeAsync<JsonElement>("JoinActivity", room);
            await hostHub.InvokeAsync<JsonElement>(
                "Submit",
                room,
                new SubmitActivityRequest("b", null, null, null, null, null, null)
            );
        }

        await using var reconnected = await ConnectAsync(host);
        var snapshot = await reconnected.InvokeAsync<JsonElement>("GetSnapshot", room);
        var guestHub = await ConnectAsync(guest);
        await using (guestHub)
        {
            var guestSnapshot = await guestHub.InvokeAsync<JsonElement>("GetSnapshot", room);

            Assert.Equal(1, snapshot.GetProperty("currentRound").GetInt32());
            Assert.Equal("voting", snapshot.GetProperty("phase").GetString());
            Assert.Equal("b", snapshot.GetProperty("privateState").GetProperty("vote").GetString());
            Assert.Equal(
                JsonValueKind.Null,
                snapshot.GetProperty("publicState").GetProperty("votes").ValueKind
            );
            Assert.Equal(
                JsonValueKind.Null,
                guestSnapshot.GetProperty("privateState").GetProperty("vote").ValueKind
            );
            Assert.DoesNotContain(
                "\"vote\":\"b\"",
                guestSnapshot.GetRawText(),
                StringComparison.OrdinalIgnoreCase
            );
        }
    }

    [Fact]
    public async Task ActivityState_push_keeps_each_guest_on_a_filtered_view()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, [guest], "trivia");
        var question = await CurrentTriviaQuestionAsync(room);
        await using var hostHub = await ConnectAsync(host);
        await using var guestHub = await ConnectAsync(guest);
        var guestState = new TaskCompletionSource<JsonElement>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        guestHub.On<JsonElement>("ActivityState", state => guestState.TrySetResult(state));
        await hostHub.InvokeAsync<JsonElement>("JoinActivity", room);
        await guestHub.InvokeAsync<JsonElement>("JoinActivity", room);

        await hostHub.InvokeAsync<JsonElement>(
            "Submit",
            room,
            new SubmitActivityRequest(null, question.CorrectIndex, null, null, null, null, null)
        );
        var delivered = await guestState.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var json = delivered.GetRawText();

        Assert.Equal(
            JsonValueKind.Null,
            delivered.GetProperty("publicState").GetProperty("correctIndex").ValueKind
        );
        Assert.Equal(
            JsonValueKind.Null,
            delivered.GetProperty("privateState").GetProperty("optionIndex").ValueKind
        );
        Assert.DoesNotContain(
            $"\"correctIndex\":{question.CorrectIndex}",
            json.Replace(" ", "", StringComparison.Ordinal),
            StringComparison.OrdinalIgnoreCase
        );
        Assert.DoesNotContain("guestSessionId", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Submit_rejects_client_supplied_score_or_role()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, [guest], "trivia");
        await using var connection = await ConnectAsync(host);
        await connection.InvokeAsync<JsonElement>("JoinActivity", room);

        var error = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<JsonElement>(
                "Submit",
                room,
                new SubmitActivityRequest(null, 0, null, null, null, 999, "host")
            )
        );
        var snapshot = await connection.InvokeAsync<JsonElement>("GetSnapshot", room);

        Assert.Contains("cannot set player identity, score, or role", error.Message);
        Assert.All(
            snapshot.GetProperty("players").EnumerateArray(),
            player =>
            {
                Assert.Equal(0, player.GetProperty("score").GetInt32());
                Assert.False(player.TryGetProperty("role", out _));
            }
        );
    }

    [Fact]
    public async Task Impostor_reconnect_snapshot_hides_the_secret_word_from_the_impostor()
    {
        var players = new[]
        {
            await OnboardAsync("Maple", "fox"),
            await OnboardAsync("Otto", "moon"),
            await OnboardAsync("Pax", "bunny"),
            await OnboardAsync("Rio", "bear"),
        };
        var room = await CreateAndStartAsync(players[0], players.Skip(1), "impostor");
        var secret = await CurrentImpostorSecretAsync(room);

        foreach (var player in players)
        {
            await using var connection = await ConnectAsync(player);
            var snapshot = await connection.InvokeAsync<JsonElement>("GetSnapshot", room);
            var json = snapshot.GetRawText();
            var role = snapshot.GetProperty("privateState").GetProperty("role").GetString();

            Assert.Equal("roles", snapshot.GetProperty("phase").GetString());
            Assert.Equal(
                JsonValueKind.Null,
                snapshot.GetProperty("publicState").GetProperty("impostorPublicId").ValueKind
            );
            Assert.Equal(
                JsonValueKind.Null,
                snapshot.GetProperty("publicState").GetProperty("word").ValueKind
            );
            if (role == "impostor")
            {
                Assert.Equal(
                    JsonValueKind.Null,
                    snapshot.GetProperty("privateState").GetProperty("word").ValueKind
                );
                Assert.DoesNotContain(secret.Word, json, StringComparison.OrdinalIgnoreCase);
            }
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
        return (session, await sessions.ListRoundsAsync(session.Id));
    }

    private async Task<HubConnection> ConnectAsync(GuestClient guest)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(
                new Uri(_factory.Server.BaseAddress!, "/hubs/activity"),
                options =>
                {
                    options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                    options.Transports = HttpTransportType.LongPolling;
                    options.Headers["Cookie"] =
                        $"{GuestSessionCookie.Name}={guest.GuestCookie}; {GuestCsrf.CookieName}={guest.CsrfCookie}";
                    options.Headers[GuestCsrf.HeaderName] = guest.CsrfToken;
                    options.Headers["Origin"] = AllowedOrigin();
                }
            )
            .Build();
        await connection.StartAsync();
        return connection;
    }

    private string AllowedOrigin()
    {
        var configuration = _factory.Services.GetRequiredService<IConfiguration>();
        return configuration["WEB_BASE_URL"] ?? configuration["Web:Origin"] ?? "http://localhost:3000";
    }

    private async Task<string> CreateAndStartAsync(
        GuestClient host,
        IEnumerable<GuestClient> guests,
        string activity
    )
    {
        var created = await CreateRoomAsync(host);
        foreach (var guest in guests)
        {
            var joined = await guest.Client.PostAsync($"/api/rooms/{created}/join", null);
            Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        }

        var started = await host.Client.PostAsync(
            $"/api/rooms/{created}/activity/start",
            JsonBody(new StartActivityRequest(activity))
        );
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return created;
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

    private async Task<GuestClient> OnboardAsync(string nickname, string avatarId)
    {
        var client = _factory.CreateClient();
        var csrfResponse = await client.GetAsync("/api/guest/csrf");
        var csrf = JsonSerializer.Deserialize<GuestCsrfToken>(
            await csrfResponse.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
        Assert.NotNull(csrf);
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, csrf.Token);
        var created = await client.PostAsync("/api/guest/create-session", null);
        var guestCookie = ReadCookieValue(ReadSetCookie(created, GuestSessionCookie.Name), GuestSessionCookie.Name);
        var csrfCookie = ReadCookieValue(ReadSetCookie(csrfResponse, GuestCsrf.CookieName), GuestCsrf.CookieName);
        await client.PostAsync("/api/guest/attest-age", null);
        var profile = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate(nickname, avatarId))
        );
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        return new GuestClient(client, guestCookie, csrfCookie, csrf.Token);
    }

    private static StringContent JsonBody(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    private static string ReadSetCookie(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        return Assert.Single(
            values,
            value => value.StartsWith($"{name}=", StringComparison.Ordinal)
        );
    }

    private static string ReadCookieValue(string setCookie, string name)
    {
        var start = name.Length + 1;
        var end = setCookie.IndexOf(';', start);
        return end < 0 ? setCookie[start..] : setCookie[start..end];
    }

    private sealed record GuestClient(
        HttpClient Client,
        string GuestCookie,
        string CsrfCookie,
        string CsrfToken
    );
}

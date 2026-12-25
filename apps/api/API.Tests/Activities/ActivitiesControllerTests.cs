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

namespace API.Tests.Activities;

public class ActivitiesControllerTests : IAsyncLifetime
{
    private GuestSessionApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory();
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Non_member_cannot_read_or_submit_activity_state()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var stranger = await OnboardAsync("Rio", "bear");
        var room = await CreateAndStartAsync(host, guest, "trivia");

        var read = await stranger.Client.GetAsync($"/api/rooms/{room}/activity");
        var submit = await stranger.Client.PostAsync(
            $"/api/rooms/{room}/activity/actions",
            JsonBody(new SubmitActivityRequest(null, 0, null, null, null, null, null))
        );

        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, submit.StatusCode);
    }

    [Fact]
    public async Task Trivia_and_impostor_payloads_hide_secrets_before_reveal()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        var triviaRoom = await CreateAndStartAsync(first, second, "trivia");
        var trivia = await first.Client.GetAsync($"/api/rooms/{triviaRoom}/activity");
        var triviaBody = await trivia.Content.ReadAsStringAsync();

        var players = new[]
        {
            first,
            second,
            await OnboardAsync("Pax", "bunny"),
            await OnboardAsync("Rio", "bear"),
        };
        var impostorRoom = await CreateRoomAsync(players[0], "public", 8);
        foreach (var player in players.Skip(1))
        {
            await player.Client.PostAsync($"/api/rooms/{impostorRoom}/join", null);
        }

        var started = await players[0].Client.PostAsync(
            $"/api/rooms/{impostorRoom}/activity/start",
            JsonBody(new StartActivityRequest("impostor"))
        );
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);

        string? secretWord = null;
        string? impostorBody = null;
        foreach (var player in players)
        {
            var response = await player.Client.GetAsync($"/api/rooms/{impostorRoom}/activity");
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain("impostorPublicId\":\"", body, StringComparison.OrdinalIgnoreCase);
            using var document = JsonDocument.Parse(body);
            var role = document.RootElement.GetProperty("privateState").GetProperty("role").GetString();
            if (role == "impostor")
            {
                impostorBody = body;
                Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("privateState").GetProperty("word").ValueKind);
            }
            else
            {
                secretWord = document.RootElement.GetProperty("privateState").GetProperty("word").GetString();
            }
        }

        Assert.Equal(HttpStatusCode.OK, trivia.StatusCode);
        Assert.Contains("\"correctIndex\":null", triviaBody.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(secretWord));
        Assert.NotNull(impostorBody);
        Assert.DoesNotContain(secretWord!, impostorBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("guestSessionId", triviaBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Trivia_categories_require_an_onboarded_guest()
    {
        var anonymous = _factory.CreateClient();
        var guest = await OnboardAsync("Maple", "fox");

        var denied = await anonymous.GetAsync("/api/trivia/categories");
        var allowed = await guest.Client.GetAsync("/api/trivia/categories");
        var body = await allowed.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Contains("Science & Nature", body);
        Assert.Contains("Geography", body);
    }

    [Fact]
    public async Task Submit_rejects_playing_as_another_guest()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var room = await CreateAndStartAsync(host, guest, "would-you-rather");
        var profile = await guest.Client.GetFromJsonAsync<GuestProfile>("/api/guest/session");

        var response = await host.Client.PostAsync(
            $"/api/rooms/{room}/activity/actions",
            JsonBody(new SubmitActivityRequest("a", null, null, null, profile!.PublicId, 50, "host"))
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<string> CreateAndStartAsync(GuestClient host, GuestClient guest, string activity)
    {
        var room = await CreateRoomAsync(host, "public", 8);
        await guest.Client.PostAsync($"/api/rooms/{room}/join", null);
        var started = await host.Client.PostAsync(
            $"/api/rooms/{room}/activity/start",
            JsonBody(new StartActivityRequest(activity))
        );
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return room;
    }

    private static async Task<string> CreateRoomAsync(GuestClient host, string type, int capacity)
    {
        var response = await host.Client.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest("Game night", type, capacity))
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

    private sealed record GuestClient(HttpClient Client);
}

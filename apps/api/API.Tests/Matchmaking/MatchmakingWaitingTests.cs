using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Matchmaking.Core;

namespace API.Tests.Matchmaking;

public class MatchmakingWaitingTests : IAsyncLifetime
{
    private GuestSessionApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory { SmallerGroupWaitSeconds = 60 };
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Two_queued_impostor_guests_see_each_other_waiting()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        await QuickAsync(first, "impostor");
        await QuickAsync(second, "impostor");

        var firstTicket = await first.GetFromJsonAsync<MatchTicketView>(
            "/api/matchmaking/tickets/current"
        );
        var secondTicket = await second.GetFromJsonAsync<MatchTicketView>(
            "/api/matchmaking/tickets/current"
        );

        Assert.Equal("queued", firstTicket!.Status);
        Assert.Equal("queued", secondTicket!.Status);
        Assert.Equal(2, firstTicket.Waiting.Count);
        Assert.Contains(firstTicket.Waiting, guest => guest.Nickname == "Maple");
        Assert.Contains(firstTicket.Waiting, guest => guest.Nickname == "Otto");
        Assert.DoesNotContain(
            "guestSessionId",
            JsonSerializer.Serialize(firstTicket),
            StringComparison.OrdinalIgnoreCase
        );

        await Task.Delay(500);
        var polled = await first.GetFromJsonAsync<MatchTicketView>(
            "/api/matchmaking/tickets/current"
        );
        Assert.Equal("queued", polled!.Status);
        Assert.Equal(2, polled.Waiting.Count);
        Assert.Contains(polled.Waiting, guest => guest.Nickname == "Otto");
    }

    private static async Task QuickAsync(HttpClient client, string activity)
    {
        var response = await client.PostAsync(
            "/api/matchmaking/quick",
            new StringContent(
                JsonSerializer.Serialize(new { activity }),
                Encoding.UTF8,
                "application/json"
            )
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpClient> OnboardAsync(string nickname, string avatarId)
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
            new StringContent(
                JsonSerializer.Serialize(new { nickname, avatarId }),
                Encoding.UTF8,
                "application/json"
            )
        );
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        return client;
    }
}

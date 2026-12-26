using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Domain.Presence;

namespace API.Tests.Presence;

public class PresenceControllerTests : IAsyncLifetime
{
    private GuestSessionApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory();
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Heartbeat_lists_the_onboarded_guest_without_internal_ids()
    {
        var guest = await OnboardAsync("Maple", "fox");

        var beat = await guest.Client.PostAsync("/api/presence/heartbeat", null);
        var listed = await guest.Client.GetFromJsonAsync<List<LobbyPresenceGuest>>("/api/presence");
        var json = JsonSerializer.Serialize(listed);

        Assert.Equal(HttpStatusCode.NoContent, beat.StatusCode);
        Assert.Contains(listed!, person => person.Nickname == "Maple" && person.AvatarId == "fox");
        Assert.DoesNotContain("guestSessionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tokenHash", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Presence_requires_an_onboarded_guest()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/presence");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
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
            new StringContent(
                JsonSerializer.Serialize(new { nickname, avatarId }),
                Encoding.UTF8,
                "application/json"
            )
        );
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        return new GuestClient(client);
    }

    private sealed record GuestClient(HttpClient Client);
}

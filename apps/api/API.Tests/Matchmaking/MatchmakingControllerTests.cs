using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Guests.Core;
using Application.Matchmaking.Command;
using Application.Matchmaking.Core;
using Application.Rooms.Core;
using Microsoft.Extensions.DependencyInjection;

namespace API.Tests.Matchmaking;

public class MatchmakingControllerTests : IAsyncLifetime
{
    private GuestSessionApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory();
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Quick_match_returns_the_existing_ticket_on_duplicate_enqueue()
    {
        var guest = await OnboardAsync("Maple", "fox");

        var first = await QuickAsync(guest.Client, "trivia");
        var second = await QuickAsync(guest.Client, "would-you-rather");
        var current = await guest.Client.GetFromJsonAsync<MatchTicketView>(
            "/api/matchmaking/tickets/current"
        );

        Assert.Equal("queued", first.Status);
        Assert.Equal("trivia", first.Activity);
        Assert.Equal(first.Activity, second.Activity);
        Assert.Equal(first.Status, current!.Status);
        Assert.DoesNotContain("guestSessionId", JsonSerializer.Serialize(first), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Concurrent_enqueue_creates_one_active_ticket()
    {
        var guest = await OnboardAsync("Rio", "bear");
        var clone = Clone(guest);

        var results = await Task.WhenAll(
            QuickResponseAsync(guest.Client, "trivia"),
            QuickResponseAsync(clone, "trivia")
        );
        var bodies = await Task.WhenAll(
            results.Select(result => result.Content.ReadFromJsonAsync<MatchTicketView>())
        );
        var current = await guest.Client.GetFromJsonAsync<MatchTicketView>(
            "/api/matchmaking/tickets/current"
        );

        Assert.All(results, result => Assert.Equal(HttpStatusCode.OK, result.StatusCode));
        Assert.Equal("trivia", bodies[0]!.Activity);
        Assert.Equal(bodies[0]!.Activity, bodies[1]!.Activity);
        Assert.Equal(bodies[0]!.ExpiresAt, bodies[1]!.ExpiresAt);
        Assert.Equal(bodies[0]!.ExpiresAt, current!.ExpiresAt);
        Assert.Equal("queued", current.Status);
    }

    [Fact]
    public async Task Two_quick_match_guests_form_a_matched_room()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        await QuickAsync(first.Client, "trivia");
        await QuickAsync(second.Client, "trivia");

        var firstTicket = await WaitForMatchAsync(first.Client);
        var secondTicket = await WaitForMatchAsync(second.Client);
        var room = await first.Client.GetFromJsonAsync<RoomSummary>(
            $"/api/rooms/{firstTicket.RoomPublicId}"
        );
        var stranger = await OnboardAsync("Rio", "bear");
        var hidden = await stranger.Client.GetAsync($"/api/rooms/{firstTicket.RoomPublicId}");
        var join = await stranger.Client.PostAsync(
            $"/api/rooms/{firstTicket.RoomPublicId}/join",
            null
        );

        Assert.Equal(firstTicket.RoomPublicId, secondTicket.RoomPublicId);
        Assert.Equal("matched", firstTicket.Status);
        Assert.Equal(2, room!.Capacity);
        Assert.Equal("matched", room.Type);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, join.StatusCode);
    }

    [Fact]
    public async Task Custom_match_does_not_claim_interest_compatibility()
    {
        var guest = await OnboardAsync("Pax", "bunny");
        var response = await guest.Client.PostAsync(
            "/api/matchmaking/custom",
            JsonBody(new CustomMatchRequest("trivia", 4, "en", ["music"]))
        );
        var body = await response.Content.ReadAsStringAsync();
        var ticket = JsonSerializer.Deserialize<MatchTicketView>(
            body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("custom", ticket!.Mode);
        Assert.Equal(4, ticket.PreferredGroupSize);
        Assert.Equal("en", ticket.Language);
        Assert.Equal(["music"], ticket.Interests);
        Assert.DoesNotContain("compatib", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("personality", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Leave_queue_clears_the_current_ticket()
    {
        var guest = await OnboardAsync("Nell", "cat");
        await QuickAsync(guest.Client, "trivia");

        var leave = await guest.Client.DeleteAsync("/api/matchmaking/tickets/current");
        var current = await guest.Client.GetAsync("/api/matchmaking/tickets/current");
        var again = await QuickAsync(guest.Client, "impostor");

        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, current.StatusCode);
        Assert.Equal("impostor", again.Activity);
    }

    [Fact]
    public async Task Expired_ticket_leaves_the_queue()
    {
        var guest = await OnboardAsync("Kojo", "owl");
        await QuickAsync(guest.Client, "trivia");
        _factory.Clock.Advance(TimeSpan.FromMinutes(2));

        var current = await WaitForMissingTicketAsync(guest.Client);

        Assert.Equal(HttpStatusCode.NotFound, current.StatusCode);
    }

    [Fact]
    public async Task Decline_closes_the_matched_room_when_too_few_players_remain()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        await QuickAsync(first.Client, "trivia");
        await QuickAsync(second.Client, "trivia");
        await WaitForMatchAsync(first.Client);
        await WaitForMatchAsync(second.Client);

        var decline = await first.Client.PostAsync("/api/matchmaking/tickets/current/decline", null);
        var firstCurrent = await first.Client.GetAsync("/api/matchmaking/tickets/current");
        var secondCurrent = await WaitForMissingTicketAsync(second.Client);

        Assert.Equal(HttpStatusCode.NoContent, decline.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, firstCurrent.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, secondCurrent.StatusCode);
    }

    [Fact]
    public async Task Leaving_a_matched_room_clears_the_ticket()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        await QuickAsync(first.Client, "trivia");
        await QuickAsync(second.Client, "trivia");
        var ticket = await WaitForMatchAsync(first.Client);
        await WaitForMatchAsync(second.Client);

        var leave = await first.Client.PostAsync($"/api/rooms/{ticket.RoomPublicId}/leave", null);
        var firstCurrent = await first.Client.GetAsync("/api/matchmaking/tickets/current");
        var secondCurrent = await WaitForMissingTicketAsync(second.Client);
        var again = await QuickAsync(first.Client, "trivia");

        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, firstCurrent.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, secondCurrent.StatusCode);
        Assert.Equal("queued", again.Status);
    }

    [Fact]
    public async Task Reading_the_matched_room_keeps_the_ticket_past_the_accept_window()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        await QuickAsync(first.Client, "trivia");
        await QuickAsync(second.Client, "trivia");
        var ticket = await WaitForMatchAsync(first.Client);
        var room = await second.Client.GetAsync($"/api/rooms/{ticket.RoomPublicId}");
        _factory.Clock.Advance(TimeSpan.FromSeconds(_factory.AcceptWindowSeconds + 1));
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<CleanupMatchmaking>().ExecuteAsync();
        }

        var firstCurrent = await first.Client.GetFromJsonAsync<MatchTicketView>(
            "/api/matchmaking/tickets/current"
        );
        var secondCurrent = await second.Client.GetFromJsonAsync<MatchTicketView>(
            "/api/matchmaking/tickets/current"
        );

        Assert.Equal(HttpStatusCode.OK, room.StatusCode);
        Assert.Equal("matched", firstCurrent!.Status);
        Assert.Equal("matched", secondCurrent!.Status);
        Assert.Equal(ticket.RoomPublicId, firstCurrent.RoomPublicId);
        Assert.Equal(ticket.RoomPublicId, secondCurrent.RoomPublicId);
    }

    [Fact]
    public async Task Rest_only_queue_expires_when_the_client_stops_checking()
    {
        var guest = await OnboardAsync("Kojo", "owl");
        await QuickAsync(guest.Client, "trivia");

        var current = await WaitForRestExpiryAsync(guest.Client);

        Assert.Equal(HttpStatusCode.NotFound, current.StatusCode);
    }

    [Fact]
    public async Task Two_impostor_guests_can_match()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        await QuickAsync(first.Client, "impostor");
        await QuickAsync(second.Client, "impostor");

        var firstTicket = await WaitForMatchAsync(first.Client);
        var secondTicket = await WaitForMatchAsync(second.Client);

        Assert.Equal("matched", firstTicket.Status);
        Assert.Equal(firstTicket.RoomPublicId, secondTicket.RoomPublicId);
    }

    [Fact]
    public async Task Concurrent_matchers_place_each_guest_in_one_room()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        await QuickAsync(first.Client, "trivia");
        await QuickAsync(second.Client, "trivia");

        using var left = _factory.Services.CreateScope();
        using var right = _factory.Services.CreateScope();
        await Task.WhenAll(
            left.ServiceProvider.GetRequiredService<MatchQueues>().ExecuteAsync(),
            right.ServiceProvider.GetRequiredService<MatchQueues>().ExecuteAsync()
        );

        var firstTicket = await WaitForMatchAsync(first.Client);
        var secondTicket = await WaitForMatchAsync(second.Client);

        Assert.Equal("matched", firstTicket!.Status);
        Assert.Equal(firstTicket.RoomPublicId, secondTicket!.RoomPublicId);
        Assert.False(string.IsNullOrWhiteSpace(firstTicket.RoomPublicId));
    }

    private async Task<HttpResponseMessage> WaitForRestExpiryAsync(HttpClient client)
    {
        var deadline = DateTime.UtcNow.AddSeconds(_factory.DisconnectGraceSeconds + 8);
        HttpResponseMessage? last = null;
        while (DateTime.UtcNow < deadline)
        {
            using (var scope = _factory.Services.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<CleanupMatchmaking>().ExecuteAsync();
            }

            last = await client.GetAsync("/api/matchmaking/tickets/current");
            if (last.StatusCode == HttpStatusCode.NotFound)
            {
                return last;
            }

            await Task.Delay(TimeSpan.FromSeconds(_factory.DisconnectGraceSeconds + 1));
        }

        return last ?? throw new TimeoutException("REST ticket did not leave the queue.");
    }

    private async Task<MatchTicketView> WaitForMatchAsync(HttpClient client)
    {
        var deadline = DateTime.UtcNow.AddSeconds(12);
        while (DateTime.UtcNow < deadline)
        {
            var ticket = await client.GetFromJsonAsync<MatchTicketView>("/api/matchmaking/tickets/current");
            if (ticket?.Status == "matched" && ticket.RoomPublicId is not null)
            {
                return ticket;
            }

            await Task.Delay(150);
        }

        throw new TimeoutException("Match was not formed.");
    }

    private static async Task<HttpResponseMessage> WaitForMissingTicketAsync(HttpClient client)
    {
        var deadline = DateTime.UtcNow.AddSeconds(8);
        HttpResponseMessage? last = null;
        while (DateTime.UtcNow < deadline)
        {
            last = await client.GetAsync("/api/matchmaking/tickets/current");
            if (last.StatusCode == HttpStatusCode.NotFound)
            {
                return last;
            }

            await Task.Delay(150);
        }

        return last ?? throw new TimeoutException("Ticket did not expire.");
    }

    private static async Task<MatchTicketView> QuickAsync(HttpClient client, string activity)
    {
        var response = await QuickResponseAsync(client, activity);
        var ticket = await response.Content.ReadFromJsonAsync<MatchTicketView>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(ticket);
        Assert.Equal("queued", ticket.Status);
        return ticket;
    }

    private static Task<HttpResponseMessage> QuickResponseAsync(HttpClient client, string activity) =>
        client.PostAsync("/api/matchmaking/quick", JsonBody(new QuickMatchRequest(activity, null)));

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
        var created = await client.PostAsync("/api/guest/create-session", null);
        var guestCookie = ReadCookie(created, GuestSessionCookie.Name);
        var csrfCookie = ReadCookie(csrfResponse, GuestCsrf.CookieName);
        await client.PostAsync("/api/guest/attest-age", null);
        var profile = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate(nickname, avatarId))
        );
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        return new GuestClient(client, guestCookie, csrfCookie, csrf.Token);
    }

    private HttpClient Clone(GuestClient source)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, source.CsrfToken);
        client.DefaultRequestHeaders.Add(
            "Cookie",
            $"{GuestSessionCookie.Name}={source.GuestCookie}; {GuestCsrf.CookieName}={source.CsrfCookie}"
        );
        return client;
    }

    private static string ReadCookie(HttpResponseMessage response, string name)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var values));
        var setCookie = Assert.Single(
            values,
            value => value.StartsWith($"{name}=", StringComparison.Ordinal)
        );
        var start = name.Length + 1;
        var end = setCookie.IndexOf(';', start);
        return setCookie[start..end];
    }

    private sealed record GuestClient(
        HttpClient Client,
        string GuestCookie,
        string CsrfCookie,
        string CsrfToken
    );

    private static StringContent JsonBody(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");
}

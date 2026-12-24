using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Guests.Core;
using Application.Matchmaking.Command;
using Application.Matchmaking.Core;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.Tests.Matchmaking;

public class LobbyHubTests : IAsyncLifetime
{
    private GuestSessionApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new GuestSessionApiFactory();
        return _factory.InitializeAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Match_found_is_pushed_to_waiting_lobby_connections()
    {
        var first = await OnboardAsync("Maple", "fox");
        var second = await OnboardAsync("Otto", "moon");
        await using var firstHub = await ConnectAsync(first);
        await using var secondHub = await ConnectAsync(second);
        var found = new TaskCompletionSource<MatchTicketView>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        firstHub.On<MatchTicketView>("MatchFound", ticket => found.TrySetResult(ticket));

        await QuickAsync(first.Client, "trivia");
        await QuickAsync(second.Client, "trivia");
        var completed = await Task.WhenAny(found.Task, Task.Delay(8000));

        Assert.Same(found.Task, completed);
        var ticket = await found.Task;
        Assert.Equal("matched", ticket.Status);
        Assert.False(string.IsNullOrWhiteSpace(ticket.RoomPublicId));
    }

    [Fact]
    public async Task Disconnected_guest_leaves_the_queue_after_grace()
    {
        var guest = await OnboardAsync("Pax", "bunny");
        var hub = await ConnectAsync(guest);
        await QuickAsync(guest.Client, "trivia");
        await hub.StopAsync();
        await hub.DisposeAsync();

        var current = await WaitForCleanupAsync(guest.Client);

        Assert.Equal(HttpStatusCode.NotFound, current.StatusCode);
    }

    private async Task<HubConnection> ConnectAsync(GuestClient guest)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(
                new Uri(_factory.Server.BaseAddress!, "/hubs/lobby"),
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

    private static async Task QuickAsync(HttpClient client, string activity)
    {
        var response = await client.PostAsync(
            "/api/matchmaking/quick",
            JsonBody(new QuickMatchRequest(activity, null))
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpResponseMessage> WaitForCleanupAsync(HttpClient client)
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

            await Task.Delay(150);
        }

        return last ?? throw new TimeoutException("Disconnected ticket did not leave the queue.");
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
        var created = await client.PostAsync("/api/guest/create-session", null);
        var guestCookie = ReadCookie(created, GuestSessionCookie.Name);
        var csrfCookie = ReadCookie(csrfResponse, GuestCsrf.CookieName);
        await client.PostAsync("/api/guest/attest-age", null);
        var profileResponse = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate(nickname, avatarId))
        );
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        return new GuestClient(client, guestCookie, csrfCookie, csrf.Token);
    }

    private static StringContent JsonBody(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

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
}

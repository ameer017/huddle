using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Chat.Core;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence;

namespace API.Tests.Security;

public class TrustBoundaryTests
{
    [Fact]
    public async Task Join_invitation_rejects_an_expired_token()
    {
        await using var factory = new GuestSessionApiFactory();
        var host = await OnboardAsync("Pax", "bunny", factory);
        var guest = await OnboardAsync("Rio", "bear", factory);
        var created = await CreateRoomAsync(host, "Pax and friends", "private", 8);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HuddleDbContext>();
            var invitation = Assert.Single(await db.RoomInvitations.ToListAsync());
            db.Entry(invitation).Property(item => item.ExpiresAt).CurrentValue = factory
                .Clock.GetUtcNow()
                .AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var hostView = await host.Client.GetAsync($"/api/rooms/{created.PublicId}");
        var response = await guest.Client.PostAsync(
            "/api/invitations/join",
            JsonBody(new JoinInvitationRequest(created.InvitationToken ?? ""))
        );

        Assert.Equal(HttpStatusCode.OK, hostView.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetCurrent_rejects_a_session_past_absolute_expiry()
    {
        await using var factory = new GuestSessionApiFactory();
        var client = factory.CreateClient();
        await AttachCsrfAsync(client);
        await client.PostAsync("/api/guest/create-session", null);

        for (var step = 0; step < 4; step++)
        {
            factory.Clock.Advance(TimeSpan.FromDays(6));
            var renewed = await client.GetAsync("/api/guest/session");
            Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        }

        factory.Clock.Advance(TimeSpan.FromDays(6));
        var expired = await client.GetAsync("/api/guest/session");

        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
    }

    [Fact]
    public async Task Session_create_rate_limit_is_shared_across_api_instances()
    {
        var prefix = $"rlcreate{Guid.NewGuid():N}";
        await using var first = new GuestSessionApiFactory
        {
            CreatePermitLimit = 1,
            RateLimitRedisPrefix = prefix,
        };
        await using var second = new GuestSessionApiFactory
        {
            CreatePermitLimit = 1,
            RateLimitRedisPrefix = prefix,
        };
        var firstClient = first.CreateClient();
        var secondClient = second.CreateClient();
        await AttachCsrfAsync(firstClient);
        await AttachCsrfAsync(secondClient);

        var accepted = await firstClient.PostAsync("/api/guest/create-session", null);
        var limited = await secondClient.PostAsync("/api/guest/create-session", null);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Chat_send_rate_limit_is_shared_across_api_instances()
    {
        var prefix = $"rlchat{Guid.NewGuid():N}";
        await using var first = new GuestSessionApiFactory
        {
            ChatSendPermitLimit = 1,
            RateLimitRedisPrefix = prefix,
        };
        await using var second = new GuestSessionApiFactory
        {
            ChatSendPermitLimit = 1,
            RateLimitRedisPrefix = prefix,
        };
        var firstHost = await OnboardAsync("Maple", "fox", first);
        var firstRoom = await CreateRoomAsync(firstHost, "Late night hangout", "public", 12);
        await using var firstHub = await ConnectAsync(firstHost, first);
        await firstHub.InvokeAsync<RoomSnapshot>("JoinRoom", firstRoom.PublicId);
        var accepted = await firstHub.InvokeAsync<ChatMessageView>(
            "SendMessage",
            firstRoom.PublicId,
            "first instance"
        );

        var secondHost = await OnboardAsync("Otto", "moon", second);
        var secondRoom = await CreateRoomAsync(secondHost, "Coffee hangout", "public", 8);
        await using var secondHub = await ConnectAsync(secondHost, second);
        await secondHub.InvokeAsync<RoomSnapshot>("JoinRoom", secondRoom.PublicId);
        var limited = await Assert.ThrowsAsync<HubException>(() =>
            secondHub.InvokeAsync<ChatMessageView>("SendMessage", secondRoom.PublicId, "second instance")
        );

        Assert.Equal("first instance", accepted.Body);
        Assert.Contains("Too many requests.", limited.Message);
    }

    [Fact]
    public async Task Chat_flood_blocks_later_reports_from_the_same_client()
    {
        await using var factory = new GuestSessionApiFactory
        {
            ChatSendPermitLimit = 1,
            ReportPermitLimit = 10_000,
        };
        var host = await OnboardAsync("Maple", "fox", factory);
        var guest = await OnboardAsync("Rio", "bear", factory);
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await using var hub = await ConnectAsync(host, factory);
        await hub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        await hub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "first");
        await Assert.ThrowsAsync<HubException>(() =>
            hub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "second")
        );
        var report = await host.Client.PostAsync(
            "/api/reports",
            JsonBody(new ReportRequest(guest.Profile.PublicId, created.PublicId, "spam", null))
        );

        Assert.Equal(HttpStatusCode.TooManyRequests, report.StatusCode);
        Assert.Equal("application/problem+json", report.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Matchmaking_rate_limits_repeated_writes_from_the_same_client()
    {
        await using var factory = new GuestSessionApiFactory { MatchmakingPermitLimit = 1 };
        var guest = await OnboardAsync("Maple", "fox", factory);

        var first = await guest.Client.PostAsync(
            "/api/matchmaking/quick",
            JsonBody(new QuickMatchRequest("trivia", null))
        );
        var second = await guest.Client.PostAsync(
            "/api/matchmaking/quick",
            JsonBody(new QuickMatchRequest("trivia", null))
        );

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
    }

    private static async Task AttachCsrfAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/guest/csrf");
        var token = JsonSerializer.Deserialize<GuestCsrfToken>(
            await response.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(token);
        client.DefaultRequestHeaders.Remove(GuestCsrf.HeaderName);
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, token.Token);
    }

    private static async Task<GuestClient> OnboardAsync(
        string nickname,
        string avatarId,
        GuestSessionApiFactory factory
    )
    {
        var client = factory.CreateClient();
        var csrfResponse = await client.GetAsync("/api/guest/csrf");
        var csrf = JsonSerializer.Deserialize<GuestCsrfToken>(
            await csrfResponse.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        Assert.Equal(HttpStatusCode.OK, csrfResponse.StatusCode);
        Assert.NotNull(csrf);
        client.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, csrf.Token);
        var created = await client.PostAsync("/api/guest/create-session", null);
        var guestCookie = ReadCookieValue(
            ReadSetCookie(created, GuestSessionCookie.Name),
            GuestSessionCookie.Name
        );
        var csrfCookie = ReadCookieValue(
            ReadSetCookie(csrfResponse, GuestCsrf.CookieName),
            GuestCsrf.CookieName
        );
        await client.PostAsync("/api/guest/attest-age", null);
        var profileResponse = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate(nickname, avatarId))
        );
        var profile = JsonSerializer.Deserialize<GuestProfile>(
            await profileResponse.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);
        Assert.NotNull(profile);
        return new GuestClient(client, profile, guestCookie, csrfCookie, csrf.Token);
    }

    private static async Task<CreatedRoom> CreateRoomAsync(
        GuestClient guest,
        string title,
        string type,
        int capacity
    )
    {
        var response = await guest.Client.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest(title, type, capacity))
        );
        var created = JsonSerializer.Deserialize<CreatedRoom>(
            await response.Content.ReadAsStringAsync(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(created);
        return created;
    }

    private static async Task<HubConnection> ConnectAsync(
        GuestClient guest,
        GuestSessionApiFactory factory
    )
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(
                new Uri(factory.Server.BaseAddress!, "/hubs/room"),
                options =>
                {
                    options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                    options.Transports = HttpTransportType.LongPolling;
                    options.Headers["Cookie"] =
                        $"{GuestSessionCookie.Name}={guest.GuestCookie}; {GuestCsrf.CookieName}={guest.CsrfCookie}";
                    options.Headers[GuestCsrf.HeaderName] = guest.CsrfToken;
                    options.Headers["Origin"] = AllowedOrigin(factory);
                }
            )
            .Build();
        await connection.StartAsync();
        return connection;
    }

    private static string AllowedOrigin(GuestSessionApiFactory factory)
    {
        var configuration = factory.Services.GetRequiredService<IConfiguration>();
        return configuration["WEB_BASE_URL"] ?? configuration["Web:Origin"] ?? "http://localhost:3000";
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
        GuestProfile Profile,
        string GuestCookie,
        string CsrfCookie,
        string CsrfToken
    );
}

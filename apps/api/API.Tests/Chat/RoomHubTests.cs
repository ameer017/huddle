using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Chat.Core;
using Application.Guests.Core;
using Application.Rooms.Core;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.Tests.Chat;

public class RoomHubTests : IClassFixture<GuestSessionApiFactory>
{
    private readonly GuestSessionApiFactory _factory;

    public RoomHubTests(GuestSessionApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Non_member_cannot_join_or_read_a_private_room()
    {
        var host = await OnboardAsync("Pax", "bunny");
        var stranger = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Pax and friends", "private", 8);
        await using var connection = await ConnectAsync(stranger);

        var error = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId)
        );

        Assert.Contains("Room was not found.", error.Message);
    }

    [Fact]
    public async Task Non_member_cannot_send_or_receive_room_messages()
    {
        var host = await OnboardAsync("Maple", "fox");
        var stranger = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await using var member = await ConnectAsync(host);
        await using var outsider = await ConnectAsync(stranger);
        var received = new TaskCompletionSource<ChatMessageView>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        outsider.On<ChatMessageView>("MessageReceived", message => received.TrySetResult(message));
        await member.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        var sendError = await Assert.ThrowsAsync<HubException>(() =>
            outsider.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "sneaky")
        );
        var snapshotError = await Assert.ThrowsAsync<HubException>(() =>
            outsider.InvokeAsync<RoomSnapshot>("GetSnapshot", created.PublicId)
        );
        await member.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "hello room");
        var leaked = await Task.WhenAny(received.Task, Task.Delay(750));

        Assert.Contains("Room was not found.", sendError.Message);
        Assert.Contains("Room was not found.", snapshotError.Message);
        Assert.NotSame(received.Task, leaked);
    }

    [Fact]
    public async Task Member_receives_a_persisted_message_from_the_server()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await using var hostHub = await ConnectAsync(host);
        await using var guestHub = await ConnectAsync(guest);
        var received = new TaskCompletionSource<ChatMessageView>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        guestHub.On<ChatMessageView>("MessageReceived", message => received.TrySetResult(message));
        await hostHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        var sent = await hostHub.InvokeAsync<ChatMessageView>(
            "SendMessage",
            created.PublicId,
            "hello room"
        );
        var delivered = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var snapshot = await guestHub.InvokeAsync<RoomSnapshot>("GetSnapshot", created.PublicId);

        Assert.Equal("hello room", sent.Body);
        Assert.Equal(host.Profile.PublicId, sent.SenderPublicId);
        Assert.Equal("Maple", sent.Nickname);
        Assert.Equal(sent.Body, delivered.Body);
        Assert.Equal(host.Profile.PublicId, delivered.SenderPublicId);
        Assert.Contains(snapshot.Messages, message => message.Body == "hello room");
        Assert.Contains(snapshot.Participants, participant => participant.PublicId == guest.Profile.PublicId);
        Assert.DoesNotContain("tokenHash", JsonSerializer.Serialize(snapshot), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Send_rejects_a_message_over_500_characters()
    {
        var host = await OnboardAsync("Maple", "fox");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await using var connection = await ConnectAsync(host);
        await connection.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        var tooLong = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<ChatMessageView>(
                "SendMessage",
                created.PublicId,
                new string('a', 501)
            )
        );
        var blank = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "   ")
        );
        var allowed = await connection.InvokeAsync<ChatMessageView>(
            "SendMessage",
            created.PublicId,
            new string('a', 500)
        );

        Assert.Contains("Message must be 1 to 500 characters.", tooLong.Message);
        Assert.Contains("Message is required.", blank.Message);
        Assert.Equal(500, allowed.Body.Length);
    }

    [Fact]
    public async Task Reconnect_restores_membership_and_recent_messages_from_the_server()
    {
        var host = await OnboardAsync("Maple", "fox");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await using (var first = await ConnectAsync(host))
        {
            await first.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
            await first.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "still here");
        }

        await using var second = await ConnectAsync(host);
        var snapshot = await second.InvokeAsync<RoomSnapshot>("GetSnapshot", created.PublicId);

        Assert.Equal(created.PublicId, snapshot.Room.PublicId);
        Assert.Contains(
            snapshot.Participants,
            participant => participant.PublicId == host.Profile.PublicId
        );
        Assert.Contains(snapshot.Messages, message => message.Body == "still here");
        Assert.Contains(snapshot.Presence, person => person.PublicId == host.Profile.PublicId);
    }

    [Fact]
    public async Task Reconnect_does_not_restore_a_guest_who_already_left()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Otto", "moon");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await using (var connected = await ConnectAsync(guest))
        {
            await connected.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        }

        var left = await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/leave", null);
        await using var again = await ConnectAsync(guest);
        var error = await Assert.ThrowsAsync<HubException>(() =>
            again.InvokeAsync<RoomSnapshot>("GetSnapshot", created.PublicId)
        );

        Assert.Equal(HttpStatusCode.NoContent, left.StatusCode);
        Assert.Contains("Room was not found.", error.Message);
    }

    [Fact]
    public async Task Send_uses_the_cookie_guest_and_ignores_a_client_supplied_identity()
    {
        var host = await OnboardAsync("Maple", "fox");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await using var connection = await ConnectAsync(host);
        await connection.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        var sent = await connection.InvokeAsync<ChatMessageView>(
            "SendMessage",
            created.PublicId,
            "from the cookie"
        );
        var spoof = await Assert.ThrowsAnyAsync<Exception>(() =>
            connection.InvokeAsync<ChatMessageView>(
                "SendMessage",
                created.PublicId,
                "from the cookie",
                "gst_spoofed",
                "host"
            )
        );

        Assert.Equal(host.Profile.PublicId, sent.SenderPublicId);
        Assert.Equal("Maple", sent.Nickname);
        Assert.NotEqual("gst_spoofed", sent.SenderPublicId);
        Assert.NotNull(spoof);
    }

    [Fact]
    public async Task Hub_rejects_a_missing_csrf_token()
    {
        var host = await OnboardAsync("Maple", "fox");
        await using var connection = BuildConnection(host.GuestCookie, host.CsrfCookie, csrfToken: null);

        var error = await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());

        Assert.NotNull(error);
    }

    [Fact]
    public async Task Hub_rejects_a_foreign_or_missing_origin()
    {
        var host = await OnboardAsync("Maple", "fox");
        await using var foreign = BuildConnection(
            host.GuestCookie,
            host.CsrfCookie,
            host.CsrfToken,
            origin: "https://evil.example"
        );
        await using var missing = BuildConnection(
            host.GuestCookie,
            host.CsrfCookie,
            host.CsrfToken,
            origin: null
        );

        var foreignError = await Assert.ThrowsAnyAsync<Exception>(() => foreign.StartAsync());
        var missingError = await Assert.ThrowsAnyAsync<Exception>(() => missing.StartAsync());

        Assert.NotNull(foreignError);
        Assert.NotNull(missingError);
    }

    [Fact]
    public async Task Send_rate_limits_repeated_messages_from_the_same_client()
    {
        await using var factory = new GuestSessionApiFactory { ChatSendPermitLimit = 1 };
        var host = await OnboardAsync("Maple", "fox", factory);
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await using var connection = await ConnectAsync(host, factory);
        await connection.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        var first = await connection.InvokeAsync<ChatMessageView>(
            "SendMessage",
            created.PublicId,
            "first"
        );
        var limited = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "second")
        );

        Assert.Equal("first", first.Body);
        Assert.Contains("Too many requests.", limited.Message);
    }

    private async Task<HubConnection> ConnectAsync(
        GuestClient guest,
        GuestSessionApiFactory? factory = null
    )
    {
        var connection = BuildConnection(
            guest.GuestCookie,
            guest.CsrfCookie,
            guest.CsrfToken,
            factory: factory
        );
        await connection.StartAsync();
        return connection;
    }

    private HubConnection BuildConnection(
        string guestCookie,
        string csrfCookie,
        string? csrfToken,
        string? origin = "allowed",
        GuestSessionApiFactory? factory = null
    )
    {
        var host = factory ?? _factory;
        return new HubConnectionBuilder()
            .WithUrl(
                new Uri(host.Server.BaseAddress!, "/hubs/room"),
                options =>
                {
                    options.HttpMessageHandlerFactory = _ => host.Server.CreateHandler();
                    options.Transports = HttpTransportType.LongPolling;
                    options.Headers["Cookie"] = string.IsNullOrWhiteSpace(csrfCookie)
                        ? $"{GuestSessionCookie.Name}={guestCookie}"
                        : $"{GuestSessionCookie.Name}={guestCookie}; {GuestCsrf.CookieName}={csrfCookie}";
                    if (!string.IsNullOrWhiteSpace(csrfToken))
                    {
                        options.Headers[GuestCsrf.HeaderName] = csrfToken;
                    }

                    if (origin == "allowed")
                    {
                        options.Headers["Origin"] = AllowedOrigin(host);
                    }
                    else if (!string.IsNullOrWhiteSpace(origin))
                    {
                        options.Headers["Origin"] = origin;
                    }
                }
            )
            .Build();
    }

    private static string AllowedOrigin(GuestSessionApiFactory factory)
    {
        var configuration = factory.Services.GetRequiredService<IConfiguration>();
        return configuration["WEB_BASE_URL"] ?? configuration["Web:Origin"] ?? "http://localhost:3000";
    }

    private async Task<GuestClient> OnboardAsync(
        string nickname,
        string avatarId,
        GuestSessionApiFactory? factory = null
    )
    {
        var client = (factory ?? _factory).CreateClient();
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

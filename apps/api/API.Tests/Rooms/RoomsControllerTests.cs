using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Guests;
using API.Tests.Guests;
using Application.Guests.Core;
using Application.Rooms.Core;
using Domain.Chat;
using Microsoft.Extensions.DependencyInjection;

namespace API.Tests.Rooms;

public class RoomsControllerTests : IClassFixture<GuestSessionApiFactory>
{
    private readonly GuestSessionApiFactory _factory;

    public RoomsControllerTests(GuestSessionApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task List_rejects_a_missing_session()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/rooms");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_rejects_a_guest_who_has_not_onboarded()
    {
        var client = await CreateReadyClientAsync();
        await client.PostAsync("/api/guest/create-session", null);

        var response = await client.GetAsync("/api/rooms");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Create_public_room_lists_it_for_discovery()
    {
        var host = await OnboardAsync("Maple", "fox");

        var createdResponse = await host.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest("Late night hangout", "public", 12))
        );
        var createdBody = await createdResponse.Content.ReadAsStringAsync();
        var created = ReadCreated(createdBody);
        var listed = await host.GetFromJsonAsync<List<RoomSummary>>("/api/rooms");

        Assert.Equal(HttpStatusCode.OK, createdResponse.StatusCode);
        Assert.NotNull(created);
        Assert.StartsWith("rm_", created.PublicId);
        Assert.Null(created.InvitationToken);
        Assert.Equal(1, created.Occupancy);
        AssertPublicBody(createdBody);
        Assert.Contains(listed!, room => room.PublicId == created.PublicId);
    }

    [Fact]
    public async Task Create_private_room_returns_the_invitation_once_and_hides_the_room()
    {
        var host = await OnboardAsync("Pax", "bunny");
        var stranger = await OnboardAsync("Rio", "bear");

        var createdResponse = await host.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest("Pax and friends", "private", 8))
        );
        var createdBody = await createdResponse.Content.ReadAsStringAsync();
        var created = ReadCreated(createdBody);
        var listed = await stranger.GetFromJsonAsync<List<RoomSummary>>("/api/rooms");
        var hidden = await stranger.GetAsync($"/api/rooms/{created!.PublicId}");
        var members = await stranger.GetAsync($"/api/rooms/{created.PublicId}/participants");
        var joinById = await stranger.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        var hostView = await host.GetAsync($"/api/rooms/{created.PublicId}");
        var hostBody = await hostView.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, createdResponse.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(created.InvitationToken));
        Assert.DoesNotContain(listed!, room => room.PublicId == created.PublicId);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, members.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, joinById.StatusCode);
        Assert.Equal(HttpStatusCode.OK, hostView.StatusCode);
        Assert.DoesNotContain(created.InvitationToken, hostBody);
        AssertPublicBody(createdBody);
        AssertPublicBody(hostBody);
    }

    [Fact]
    public async Task Join_invitation_lets_a_guest_enter_a_private_room()
    {
        var host = await OnboardAsync("Pax", "bunny");
        var guest = await OnboardAsync("Otto", "moon");
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Pax and friends", "private", 8))
                )
            ).Content.ReadAsStringAsync()
        );

        var joined = await JoinInvitationAsync(guest, created!.InvitationToken);
        var details = await guest.GetAsync($"/api/rooms/{created.PublicId}");
        var participants = await guest.GetFromJsonAsync<List<RoomParticipantView>>(
            $"/api/rooms/{created.PublicId}/participants"
        );

        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.Equal(2, participants!.Count);
        Assert.Contains(participants, participant => participant.Role == "host");
        Assert.All(
            participants,
            participant =>
            {
                Assert.StartsWith("gst_", participant.PublicId);
                Assert.False(string.IsNullOrWhiteSpace(participant.Nickname));
            }
        );
    }

    [Fact]
    public async Task Join_invitation_rejects_an_unknown_token()
    {
        var guest = await OnboardAsync("Otto", "moon");

        var response = await JoinInvitationAsync(guest, "not-a-real-token");
        var pathJoin = await guest.PostAsync("/api/invitations/not-a-real-token/join", null);

        Assert.Equal(HttpStatusCode.NotFound, pathJoin.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Concurrent_joins_cannot_exceed_capacity()
    {
        await using var factory = new GuestSessionApiFactory();
        var host = await OnboardAsync("Maple", "fox", factory);
        var first = await OnboardAsync("Rio", "bear", factory);
        var second = await OnboardAsync("Nell", "cat", factory);
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Small hangout", "public", 2))
                )
            ).Content.ReadAsStringAsync()
        );

        var results = await Task.WhenAll(
            first.PostAsync($"/api/rooms/{created!.PublicId}/join", null),
            second.PostAsync($"/api/rooms/{created.PublicId}/join", null)
        );
        var details = await host.GetFromJsonAsync<RoomSummary>($"/api/rooms/{created.PublicId}");

        Assert.Equal(1, results.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, results.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(2, details!.Occupancy);
    }

    [Fact]
    public async Task Mine_lists_private_rooms_the_guest_already_belongs_to()
    {
        var host = await OnboardAsync("Pax", "bunny");
        var guest = await OnboardAsync("Otto", "moon");
        var stranger = await OnboardAsync("Rio", "bear");
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Pax and friends", "private", 8))
                )
            ).Content.ReadAsStringAsync()
        );
        await JoinInvitationAsync(guest, created!.InvitationToken);

        var hostMine = await host.GetFromJsonAsync<List<RoomSummary>>("/api/rooms/mine");
        var guestMine = await guest.GetFromJsonAsync<List<RoomSummary>>("/api/rooms/mine");
        var strangerMine = await stranger.GetFromJsonAsync<List<RoomSummary>>("/api/rooms/mine");
        var discovery = await stranger.GetFromJsonAsync<List<RoomSummary>>("/api/rooms");

        Assert.Contains(hostMine!, room => room.PublicId == created.PublicId);
        Assert.Equal(created.PublicId, Assert.Single(guestMine!).PublicId);
        Assert.Empty(strangerMine!);
        Assert.DoesNotContain(discovery!, room => room.PublicId == created.PublicId);
    }

    [Fact]
    public async Task Host_can_reissue_a_private_invitation_and_revoke_the_old_token()
    {
        var host = await OnboardAsync("Pax", "bunny");
        var guest = await OnboardAsync("Otto", "moon");
        var member = await OnboardAsync("Nell", "cat");
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Pax and friends", "private", 8))
                )
            ).Content.ReadAsStringAsync()
        );
        await JoinInvitationAsync(member, created!.InvitationToken);

        var reissuedResponse = await host.PostAsync(
            $"/api/rooms/{created.PublicId}/invitations",
            null
        );
        var reissuedBody = await reissuedResponse.Content.ReadAsStringAsync();
        var reissued = ReadCreated(reissuedBody);
        var oldJoin = await JoinInvitationAsync(guest, created.InvitationToken);
        var newJoin = await JoinInvitationAsync(guest, reissued!.InvitationToken);
        var memberReissue = await member.PostAsync(
            $"/api/rooms/{created.PublicId}/invitations",
            null
        );

        Assert.Equal(HttpStatusCode.OK, reissuedResponse.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(reissued.InvitationToken));
        Assert.NotEqual(created.InvitationToken, reissued.InvitationToken);
        Assert.DoesNotContain(reissued.InvitationToken, reissued.PublicId);
        AssertPublicBody(reissuedBody);
        Assert.Equal(HttpStatusCode.NotFound, oldJoin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newJoin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberReissue.StatusCode);
    }

    [Fact]
    public async Task Leave_returns_when_presence_still_lists_a_dead_connection()
    {
        var host = await OnboardAsync("Maple", "fox");
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Late night hangout", "public", 12))
                )
            ).Content.ReadAsStringAsync()
        );
        var profile = await host.GetFromJsonAsync<GuestProfile>("/api/guest/session");
        var presence = _factory.Services.GetRequiredService<IRoomPresence>();
        await presence.JoinAsync(
            "dead-connection-after-restart",
            created!.PublicId,
            new PresenceGuest(profile!.PublicId, profile.Nickname!, profile.AvatarId!)
        );

        var leave = host.PostAsync($"/api/rooms/{created.PublicId}/leave", null);
        var finished = await Task.WhenAny(leave, Task.Delay(TimeSpan.FromSeconds(5)));
        var remaining = await presence.ListConnectionIdsAsync(
            created.PublicId,
            profile.PublicId
        );

        Assert.Same(leave, finished);
        Assert.Equal(HttpStatusCode.NoContent, (await leave).StatusCode);
        Assert.Empty(remaining);
    }

    [Fact]
    public async Task Leave_frees_a_seat_and_close_blocks_private_joins()
    {
        var host = await OnboardAsync("Pax", "bunny");
        var guest = await OnboardAsync("Otto", "moon");
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Pax and friends", "private", 8))
                )
            ).Content.ReadAsStringAsync()
        );
        await JoinInvitationAsync(guest, created!.InvitationToken);

        var leave = await guest.PostAsync($"/api/rooms/{created.PublicId}/leave", null);
        var afterLeave = await host.GetFromJsonAsync<RoomSummary>($"/api/rooms/{created.PublicId}");
        var close = await host.PostAsync($"/api/rooms/{created.PublicId}/close", null);
        var rejoin = await JoinInvitationAsync(guest, created.InvitationToken);

        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        Assert.Equal(1, afterLeave!.Occupancy);
        Assert.Equal(HttpStatusCode.NoContent, close.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, rejoin.StatusCode);
    }

    [Fact]
    public async Task Rejoin_after_leave_restores_public_membership()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Late night hangout", "public", 12))
                )
            ).Content.ReadAsStringAsync()
        );

        var firstJoin = await guest.PostAsync($"/api/rooms/{created!.PublicId}/join", null);
        var leave = await guest.PostAsync($"/api/rooms/{created.PublicId}/leave", null);
        var rejoin = await guest.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        var details = await host.GetFromJsonAsync<RoomSummary>($"/api/rooms/{created.PublicId}");

        Assert.Equal(HttpStatusCode.OK, firstJoin.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        Assert.Equal(HttpStatusCode.OK, rejoin.StatusCode);
        Assert.Equal(2, details!.Occupancy);
    }

    [Fact]
    public async Task Host_leave_transfers_private_room_ownership()
    {
        var host = await OnboardAsync("Pax", "bunny");
        var guest = await OnboardAsync("Otto", "moon");
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Pax and friends", "private", 8))
                )
            ).Content.ReadAsStringAsync()
        );
        await JoinInvitationAsync(guest, created!.InvitationToken);

        var leave = await host.PostAsync($"/api/rooms/{created.PublicId}/leave", null);
        var participants = await guest.GetFromJsonAsync<List<RoomParticipantView>>(
            $"/api/rooms/{created.PublicId}/participants"
        );
        var close = await guest.PostAsync($"/api/rooms/{created.PublicId}/close", null);
        var formerHostClose = await host.PostAsync($"/api/rooms/{created.PublicId}/close", null);

        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        Assert.Equal("host", Assert.Single(participants!).Role);
        Assert.Equal(HttpStatusCode.NoContent, close.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, formerHostClose.StatusCode);
    }

    [Fact]
    public async Task Expired_public_rooms_leave_discovery_and_reject_joins()
    {
        await using var factory = new GuestSessionApiFactory();
        var host = await OnboardAsync("Maple", "fox", factory);
        var guest = await OnboardAsync("Rio", "bear", factory);
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Late night hangout", "public", 12))
                )
            ).Content.ReadAsStringAsync()
        );
        factory.Clock.Advance(TimeSpan.FromHours(24));

        var listed = await guest.GetFromJsonAsync<List<RoomSummary>>("/api/rooms");
        var join = await guest.PostAsync($"/api/rooms/{created!.PublicId}/join", null);
        var details = await host.GetFromJsonAsync<RoomSummary>($"/api/rooms/{created.PublicId}");

        Assert.DoesNotContain(listed!, room => room.PublicId == created.PublicId);
        Assert.Equal(HttpStatusCode.Conflict, join.StatusCode);
        Assert.Equal("expired", details!.Status);
    }

    [Fact]
    public async Task Close_rejects_a_public_room()
    {
        var host = await OnboardAsync("Maple", "fox");
        var created = ReadCreated(
            await (
                await host.PostAsync(
                    "/api/rooms",
                    JsonBody(new CreateRoomRequest("Late night hangout", "public", 12))
                )
            ).Content.ReadAsStringAsync()
        );

        var close = await host.PostAsync($"/api/rooms/{created!.PublicId}/close", null);

        Assert.Equal(HttpStatusCode.Forbidden, close.StatusCode);
    }

    [Fact]
    public async Task Create_rate_limits_repeated_writes_from_the_same_client()
    {
        await using var factory = new GuestSessionApiFactory { RoomWritePermitLimit = 1 };
        var host = await OnboardAsync("Maple", "fox", factory);

        var first = await host.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest("Late night hangout", "public", 12))
        );
        var second = await host.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest("Coffee hangout", "public", 8))
        );

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
    }

    [Fact]
    public async Task Create_rejects_a_missing_csrf_token()
    {
        var client = _factory.CreateClient();
        await AttachCsrfAsync(client);
        await OnboardExistingAsync(client, "Maple", "fox");
        client.DefaultRequestHeaders.Remove(GuestCsrf.HeaderName);

        var response = await client.PostAsync(
            "/api/rooms",
            JsonBody(new CreateRoomRequest("Late night hangout", "public", 12))
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpClient> OnboardAsync(
        string nickname,
        string avatarId,
        GuestSessionApiFactory? factory = null
    )
    {
        var client = await CreateReadyClientAsync(factory);
        await OnboardExistingAsync(client, nickname, avatarId);
        return client;
    }

    private static async Task OnboardExistingAsync(
        HttpClient client,
        string nickname,
        string avatarId
    )
    {
        await client.PostAsync("/api/guest/create-session", null);
        await client.PostAsync("/api/guest/attest-age", null);
        var profile = await client.PatchAsync(
            "/api/guest/update-profile",
            JsonBody(new GuestProfileUpdate(nickname, avatarId))
        );
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
    }

    private async Task<HttpClient> CreateReadyClientAsync(GuestSessionApiFactory? factory = null)
    {
        var client = (factory ?? _factory).CreateClient();
        return await AttachCsrfAsync(client);
    }

    private static async Task<HttpClient> AttachCsrfAsync(HttpClient client)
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
        return client;
    }

    private static Task<HttpResponseMessage> JoinInvitationAsync(HttpClient client, string? token) =>
        client.PostAsync("/api/invitations/join", JsonBody(new JoinInvitationRequest(token ?? "")));

    private static StringContent JsonBody(object value) =>
        new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    private static CreatedRoom? ReadCreated(string body) =>
        JsonSerializer.Deserialize<CreatedRoom>(
            body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        );

    private static void AssertPublicBody(string body)
    {
        Assert.DoesNotContain("tokenHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hostGuestSessionId", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"id\"", body, StringComparison.OrdinalIgnoreCase);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using API.Chat;
using API.Guests;
using API.Tests.Guests;
using Application.Chat.Core;
using Application.Guests.Core;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Domain.Moderation;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Persistence;

namespace API.Tests.Moderation;

public class ModerationControllerTests : IClassFixture<GuestSessionApiFactory>
{
    private readonly GuestSessionApiFactory _factory;

    public ModerationControllerTests(GuestSessionApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Guest_can_report_block_and_mute_another_participant()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);

        var report = await host.Client.PostAsync(
            "/api/reports",
            JsonBody(
                new ReportRequest(guest.Profile.PublicId, created.PublicId, "spam", "Repeated the same line.")
            )
        );
        var block = await host.Client.PostAsync(
            "/api/blocks",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        var mute = await host.Client.PostAsync(
            "/api/mutes",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        var reportBody = await report.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NoContent, report.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, block.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, mute.StatusCode);
        Assert.DoesNotContain("guestSessionId", reportBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(host.Profile.PublicId, reportBody);
        Assert.DoesNotContain("Repeated the same line.", reportBody);
    }

    [Fact]
    public async Task Report_snapshot_is_stored_and_not_readable_from_public_endpoints()
    {
        await using var factory = new GuestSessionApiFactory();
        var host = await OnboardAsync("Maple", "fox", factory);
        var guest = await OnboardAsync("Rio", "bear", factory);
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await using var guestHub = await ConnectAsync(guest, factory);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "you are awful");

        var report = await host.Client.PostAsync(
            "/api/reports",
            JsonBody(new ReportRequest(guest.Profile.PublicId, created.PublicId, "harassment", null))
        );
        var listed = await host.Client.GetAsync("/api/reports");
        var reportBody = await report.Content.ReadAsStringAsync();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HuddleDbContext>();
        var stored = Assert.Single(await db.ModerationReports.Include(item => item.Context).ToListAsync());

        Assert.Equal(HttpStatusCode.NoContent, report.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, listed.StatusCode);
        Assert.Equal("you are awful", Assert.Single(stored.Context).Body);
        Assert.DoesNotContain("you are awful", reportBody);
        Assert.DoesNotContain("guestSessionId", reportBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Report_snapshot_remains_after_ordinary_chat_retention()
    {
        await using var factory = new GuestSessionApiFactory();
        var host = await OnboardAsync("Maple", "fox", factory);
        var guest = await OnboardAsync("Rio", "bear", factory);
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await using var guestHub = await ConnectAsync(guest, factory);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "keep this for review");
        var filed = await host.Client.PostAsync(
            "/api/reports",
            JsonBody(new ReportRequest(guest.Profile.PublicId, created.PublicId, "hate", null))
        );

        factory.Clock.Advance(TimeSpan.FromHours(24));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HuddleDbContext>();
        var room = Assert.Single(await db.Rooms.ToListAsync());
        var history = scope.ServiceProvider.GetRequiredService<ChatHistory>();
        var retained = await history.PruneAndListAsync(room, factory.Clock.GetUtcNow());
        var stored = Assert.Single(await db.ModerationReports.Include(item => item.Context).ToListAsync());

        Assert.Equal(HttpStatusCode.NoContent, filed.StatusCode);
        Assert.DoesNotContain(retained, message => message.Body == "keep this for review");
        Assert.Equal("keep this for review", Assert.Single(stored.Context).Body);
        Assert.Empty(await db.Messages.ToListAsync());
    }

    [Fact]
    public async Task Block_hides_messages_from_the_blocked_guest_in_the_same_room()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/blocks",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        await using var hostHub = await ConnectAsync(host);
        await using var guestHub = await ConnectAsync(guest);
        var received = new TaskCompletionSource<ChatMessageView>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        hostHub.On<ChatMessageView>("MessageReceived", message => received.TrySetResult(message));
        await hostHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        await guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "can you hear me");
        var leaked = await Task.WhenAny(received.Task, Task.Delay(750));
        var snapshot = await hostHub.InvokeAsync<RoomSnapshot>("GetSnapshot", created.PublicId);

        Assert.NotSame(received.Task, leaked);
        Assert.DoesNotContain(snapshot.Messages, message => message.Body == "can you hear me");
        Assert.DoesNotContain(
            snapshot.Participants,
            participant => participant.PublicId == guest.Profile.PublicId
        );
    }

    [Fact]
    public async Task Unblock_restores_live_messages_and_presence()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/blocks",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        await using var hostHub = await ConnectAsync(host);
        await using var guestHub = await ConnectAsync(guest);
        var received = new TaskCompletionSource<ChatMessageView>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        hostHub.On<ChatMessageView>("MessageReceived", message => received.TrySetResult(message));
        await hostHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "while blocked");

        var unblock = await host.Client.DeleteAsync($"/api/blocks/{guest.Profile.PublicId}");
        await guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "after unblock");
        var delivered = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var snapshot = await hostHub.InvokeAsync<RoomSnapshot>("GetSnapshot", created.PublicId);

        Assert.Equal(HttpStatusCode.NoContent, unblock.StatusCode);
        Assert.Equal("after unblock", delivered.Body);
        Assert.Contains(snapshot.Messages, message => message.Body == "while blocked");
        Assert.Contains(snapshot.Presence, person => person.PublicId == guest.Profile.PublicId);
        Assert.Contains(
            snapshot.Participants,
            participant => participant.PublicId == guest.Profile.PublicId
        );
    }

    [Fact]
    public async Task Block_list_works_without_a_shared_room_and_shows_only_the_callers_blocks()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/blocks",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        await host.Client.PostAsync($"/api/rooms/{created.PublicId}/leave", null);

        var listed = await host.Client.GetAsync("/api/blocks");
        var body = await listed.Content.ReadAsStringAsync();
        var blockedGuestList = await guest.Client.GetFromJsonAsync<List<HiddenGuestView>>(
            "/api/blocks"
        );
        var unblock = await host.Client.DeleteAsync($"/api/blocks/{guest.Profile.PublicId}");
        var afterUnblock = await host.Client.GetFromJsonAsync<List<HiddenGuestView>>("/api/blocks");

        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        using var document = JsonDocument.Parse(body);
        var item = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal(
            ["avatarId", "nickname", "publicId"],
            item.EnumerateObject().Select(property => property.Name).Order()
        );
        Assert.Equal(guest.Profile.PublicId, item.GetProperty("publicId").GetString());
        Assert.Equal("Rio", item.GetProperty("nickname").GetString());
        Assert.NotNull(blockedGuestList);
        Assert.Empty(blockedGuestList);
        Assert.Equal(HttpStatusCode.NoContent, unblock.StatusCode);
        Assert.NotNull(afterUnblock);
        Assert.Empty(afterUnblock);
    }

    [Fact]
    public async Task Unblock_answers_the_same_for_unknown_unblocked_and_blocked_guests()
    {
        var stranger = await OnboardAsync("Nell", "cat");
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/blocks",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );

        var responses = new[]
        {
            await host.Client.DeleteAsync("/api/blocks/gst_0000000000000000"),
            await host.Client.DeleteAsync($"/api/blocks/{stranger.Profile.PublicId}"),
            await guest.Client.DeleteAsync($"/api/blocks/{host.Profile.PublicId}"),
            await host.Client.DeleteAsync($"/api/blocks/{guest.Profile.PublicId}"),
        };

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Concurrent_unblocks_both_succeed_and_write_one_audit_event()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/blocks",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        var path = $"/api/blocks/{guest.Profile.PublicId}";

        var responses = await Task.WhenAll(
            host.Client.DeleteAsync(path),
            host.Client.DeleteAsync(path)
        );

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HuddleDbContext>();
        var target = await db.GuestSessions.SingleAsync(item =>
            item.PublicId == guest.Profile.PublicId
        );
        Assert.All(
            responses,
            response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode)
        );
        Assert.Single(
            await db
                .ModerationAuditEvents.Where(item =>
                    item.TargetGuestSessionId == target.Id && item.Action == AuditActions.Unblock
                )
                .ToListAsync()
        );
    }

    [Fact]
    public async Task Unblock_requires_a_guest_session_and_csrf_token()
    {
        var host = await OnboardAsync("Maple", "fox");
        var anonymous = _factory.CreateClient();
        var csrfResponse = await anonymous.GetAsync("/api/guest/csrf");
        var csrf = await csrfResponse.Content.ReadFromJsonAsync<GuestCsrfToken>();
        Assert.NotNull(csrf);
        anonymous.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, csrf.Token);
        host.Client.DefaultRequestHeaders.Remove(GuestCsrf.HeaderName);

        var anonymousList = await anonymous.GetAsync("/api/blocks");
        var anonymousUnblock = await anonymous.DeleteAsync("/api/blocks/gst_0000000000000000");
        var withoutCsrf = await host.Client.DeleteAsync("/api/blocks/gst_0000000000000000");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousList.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousUnblock.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutCsrf.StatusCode);
    }

    [Fact]
    public async Task Unmute_restores_live_messages_and_presence()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/mutes",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        await using var hostHub = await ConnectAsync(host);
        await using var guestHub = await ConnectAsync(guest);
        var received = new TaskCompletionSource<ChatMessageView>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        hostHub.On<ChatMessageView>("MessageReceived", message => received.TrySetResult(message));
        await hostHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "while muted");

        var unmute = await host.Client.DeleteAsync(
            $"/api/mutes/{created.PublicId}/{guest.Profile.PublicId}"
        );
        await guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "after unmute");
        var delivered = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var snapshot = await hostHub.InvokeAsync<RoomSnapshot>("GetSnapshot", created.PublicId);

        Assert.Equal(HttpStatusCode.NoContent, unmute.StatusCode);
        Assert.Equal("after unmute", delivered.Body);
        Assert.Contains(snapshot.Messages, message => message.Body == "while muted");
        Assert.Contains(snapshot.Presence, person => person.PublicId == guest.Profile.PublicId);
        Assert.Contains(
            snapshot.Participants,
            participant => participant.PublicId == guest.Profile.PublicId
        );
    }

    [Fact]
    public async Task Mute_list_shows_only_the_callers_mutes_to_room_members()
    {
        var stranger = await OnboardAsync("Nell", "cat");
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/mutes",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        var path = $"/api/mutes?roomPublicId={created.PublicId}";

        var listed = await host.Client.GetAsync(path);
        var body = await listed.Content.ReadAsStringAsync();
        var mutedGuestList = await guest.Client.GetFromJsonAsync<List<HiddenGuestView>>(path);
        var nonMember = await stranger.Client.GetAsync(path);
        var unknownRoom = await host.Client.GetAsync("/api/mutes?roomPublicId=rm_unknown");
        var missingRoom = await host.Client.GetAsync("/api/mutes");

        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        using var document = JsonDocument.Parse(body);
        var item = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal(
            ["avatarId", "nickname", "publicId"],
            item.EnumerateObject().Select(property => property.Name).Order()
        );
        Assert.Equal(guest.Profile.PublicId, item.GetProperty("publicId").GetString());
        Assert.NotNull(mutedGuestList);
        Assert.Empty(mutedGuestList);
        Assert.Equal(HttpStatusCode.NotFound, nonMember.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownRoom.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingRoom.StatusCode);
    }

    [Fact]
    public async Task Unmute_works_after_both_guests_leave_the_room()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        // A third member keeps the room open.
        var stranger = await OnboardAsync("Nell", "cat");
        await stranger.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/mutes",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/leave", null);
        await host.Client.PostAsync($"/api/rooms/{created.PublicId}/leave", null);

        var unmute = await host.Client.DeleteAsync(
            $"/api/mutes/{created.PublicId}/{guest.Profile.PublicId}"
        );
        await host.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        var remaining = await host.Client.GetFromJsonAsync<List<HiddenGuestView>>(
            $"/api/mutes?roomPublicId={created.PublicId}"
        );

        Assert.Equal(HttpStatusCode.NoContent, unmute.StatusCode);
        Assert.NotNull(remaining);
        Assert.Empty(remaining);
    }

    [Fact]
    public async Task Unmute_answers_the_same_for_unknown_unmuted_and_muted_guests()
    {
        var stranger = await OnboardAsync("Nell", "cat");
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        var hidden = await CreateRoomAsync(stranger, "Private hangout", "private", 8);
        await host.Client.PostAsync(
            "/api/mutes",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );

        var responses = new[]
        {
            await host.Client.DeleteAsync($"/api/mutes/{created.PublicId}/gst_0000000000000000"),
            await host.Client.DeleteAsync($"/api/mutes/rm_unknown/{guest.Profile.PublicId}"),
            await host.Client.DeleteAsync(
                $"/api/mutes/{hidden.PublicId}/{stranger.Profile.PublicId}"
            ),
            await host.Client.DeleteAsync(
                $"/api/mutes/{created.PublicId}/{stranger.Profile.PublicId}"
            ),
            await guest.Client.DeleteAsync($"/api/mutes/{created.PublicId}/{host.Profile.PublicId}"),
            await host.Client.DeleteAsync($"/api/mutes/{created.PublicId}/{guest.Profile.PublicId}"),
        };

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Concurrent_unmutes_both_succeed_and_write_one_audit_event()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            "/api/mutes",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        var path = $"/api/mutes/{created.PublicId}/{guest.Profile.PublicId}";

        var responses = await Task.WhenAll(
            host.Client.DeleteAsync(path),
            host.Client.DeleteAsync(path)
        );

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HuddleDbContext>();
        var target = await db.GuestSessions.SingleAsync(item =>
            item.PublicId == guest.Profile.PublicId
        );
        Assert.All(
            responses,
            response => Assert.Equal(HttpStatusCode.NoContent, response.StatusCode)
        );
        Assert.Single(
            await db
                .ModerationAuditEvents.Where(item =>
                    item.TargetGuestSessionId == target.Id && item.Action == AuditActions.Unmute
                )
                .ToListAsync()
        );
    }

    [Fact]
    public async Task Unmute_requires_a_guest_session_and_csrf_token()
    {
        var host = await OnboardAsync("Maple", "fox");
        var anonymous = _factory.CreateClient();
        var csrfResponse = await anonymous.GetAsync("/api/guest/csrf");
        var csrf = await csrfResponse.Content.ReadFromJsonAsync<GuestCsrfToken>();
        Assert.NotNull(csrf);
        anonymous.DefaultRequestHeaders.Add(GuestCsrf.HeaderName, csrf.Token);
        host.Client.DefaultRequestHeaders.Remove(GuestCsrf.HeaderName);

        var anonymousList = await anonymous.GetAsync("/api/mutes?roomPublicId=rm_unknown");
        var anonymousUnmute = await anonymous.DeleteAsync("/api/mutes/rm_unknown/gst_0000000000000000");
        var withoutCsrf = await host.Client.DeleteAsync("/api/mutes/rm_unknown/gst_0000000000000000");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousList.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousUnmute.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withoutCsrf.StatusCode);
    }

    [Fact]
    public async Task Host_kick_and_mute_are_authorized_on_the_server()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var stranger = await OnboardAsync("Nell", "cat");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await stranger.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);

        var memberKick = await guest.Client.PostAsync(
            $"/api/rooms/{created.PublicId}/kick",
            JsonBody(new ModerationTargetRequest(stranger.Profile.PublicId, created.PublicId))
        );
        var hostMute = await host.Client.PostAsync(
            $"/api/rooms/{created.PublicId}/mute",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        await using var guestHub = await ConnectAsync(guest);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        var mutedSend = await Assert.ThrowsAsync<HubException>(() =>
            guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "still here")
        );
        var hostKick = await host.Client.PostAsync(
            $"/api/rooms/{created.PublicId}/kick",
            JsonBody(new ModerationTargetRequest(stranger.Profile.PublicId, created.PublicId))
        );
        var rejoin = await stranger.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);

        Assert.Equal(HttpStatusCode.Forbidden, memberKick.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, hostMute.StatusCode);
        Assert.Contains("You are muted in this room.", mutedSend.Message);
        Assert.Equal(HttpStatusCode.NoContent, hostKick.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, rejoin.StatusCode);
    }

    [Fact]
    public async Task New_guest_session_can_rejoin_a_room_after_the_previous_session_was_kicked()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        var firstJoin = await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);

        var hostKick = await host.Client.PostAsync(
            $"/api/rooms/{created.PublicId}/kick",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        var sameSessionRejoin = await guest.Client.PostAsync(
            $"/api/rooms/{created.PublicId}/join",
            null
        );
        var returning = await OnboardAsync("Rio", "bear");
        var newSessionRejoin = await returning.Client.PostAsync(
            $"/api/rooms/{created.PublicId}/join",
            null
        );

        Assert.Equal(HttpStatusCode.OK, firstJoin.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, hostKick.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, sameSessionRejoin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newSessionRejoin.StatusCode);
        Assert.NotEqual(guest.Profile.PublicId, returning.Profile.PublicId);
    }

    [Fact]
    public async Task Host_mute_still_blocks_chat_after_the_guest_rejoins()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);
        await host.Client.PostAsync(
            $"/api/rooms/{created.PublicId}/mute",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/leave", null);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);

        await using var guestHub = await ConnectAsync(guest);
        var snapshot = await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        var mutedSend = await Assert.ThrowsAsync<HubException>(() =>
            guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "back again")
        );

        Assert.True(snapshot.IsMuted);
        Assert.Contains("You are muted in this room.", mutedSend.Message);
    }

    [Fact]
    public async Task Kick_removes_the_guest_from_live_room_delivery()
    {
        var host = await OnboardAsync("Maple", "fox");
        var guest = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);
        await guest.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);

        await using var hostHub = await ConnectAsync(host);
        await using var guestHub = await ConnectAsync(guest);
        var received = new TaskCompletionSource<ChatMessageView>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var notice = new TaskCompletionSource<ModerationNotice>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        guestHub.On<ChatMessageView>("MessageReceived", message => received.TrySetResult(message));
        guestHub.On<ModerationNotice>("ModerationNotice", payload => notice.TrySetResult(payload));
        await hostHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);
        await guestHub.InvokeAsync<RoomSnapshot>("JoinRoom", created.PublicId);

        var kick = await host.Client.PostAsync(
            $"/api/rooms/{created.PublicId}/kick",
            JsonBody(new ModerationTargetRequest(guest.Profile.PublicId, created.PublicId))
        );
        var delivered = await Task.WhenAny(notice.Task, Task.Delay(2_000));
        await hostHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "after the kick");
        var leaked = await Task.WhenAny(received.Task, Task.Delay(750));
        var kickedSend = await Assert.ThrowsAsync<HubException>(() =>
            guestHub.InvokeAsync<ChatMessageView>("SendMessage", created.PublicId, "still here")
        );

        Assert.Equal(HttpStatusCode.NoContent, kick.StatusCode);
        Assert.Same(notice.Task, delivered);
        var kickedNotice = await notice.Task;
        Assert.Equal("kicked", kickedNotice.Action);
        Assert.Equal(created.PublicId, kickedNotice.RoomPublicId);
        Assert.NotSame(received.Task, leaked);
        Assert.Contains("Room was not found.", kickedSend.Message);
    }

    [Fact]
    public async Task Public_participant_list_requires_room_membership()
    {
        var host = await OnboardAsync("Maple", "fox");
        var stranger = await OnboardAsync("Rio", "bear");
        var created = await CreateRoomAsync(host, "Late night hangout", "public", 12);

        var members = await stranger.Client.GetAsync($"/api/rooms/{created.PublicId}/participants");

        Assert.Equal(HttpStatusCode.NotFound, members.StatusCode);
    }

    [Fact]
    public async Task Report_rate_limit_is_shared_across_api_instances_through_redis()
    {
        var prefix = $"rlshare{Guid.NewGuid():N}";
        await using var first = new GuestSessionApiFactory
        {
            ReportPermitLimit = 1,
            RateLimitRedisPrefix = prefix,
        };
        await using var second = new GuestSessionApiFactory
        {
            ReportPermitLimit = 1,
            RateLimitRedisPrefix = prefix,
        };
        var reporter = await OnboardAsync("Maple", "fox", first);
        var target = await OnboardAsync("Rio", "bear", first);
        var created = await CreateRoomAsync(reporter, "Late night hangout", "public", 12);
        await target.Client.PostAsync($"/api/rooms/{created.PublicId}/join", null);

        var accepted = await reporter.Client.PostAsync(
            "/api/reports",
            JsonBody(new ReportRequest(target.Profile.PublicId, created.PublicId, "spam", null))
        );

        var otherReporter = await OnboardAsync("Maple", "fox", second);
        var otherTarget = await OnboardAsync("Rio", "bear", second);
        var otherRoom = await CreateRoomAsync(otherReporter, "Coffee hangout", "public", 8);
        await otherTarget.Client.PostAsync($"/api/rooms/{otherRoom.PublicId}/join", null);
        var limited = await otherReporter.Client.PostAsync(
            "/api/reports",
            JsonBody(new ReportRequest(otherTarget.Profile.PublicId, otherRoom.PublicId, "spam", null))
        );

        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
    }

    private Task<HubConnection> ConnectAsync(GuestClient guest) => ConnectAsync(guest, _factory);

    private async Task<HubConnection> ConnectAsync(GuestClient guest, GuestSessionApiFactory factory)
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

    private async Task<GuestClient> OnboardAsync(
        string nickname,
        string avatarId,
        GuestSessionApiFactory? factory = null
    )
    {
        var host = factory ?? _factory;
        var client = host.CreateClient();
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

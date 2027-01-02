using Application.Activities.Command;
using Application.Chat.Command;
using Application.Chat.Core;
using Application.Chat.Queries;
using Application.Guests.Core;
using Application.Matchmaking.Core;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Application.Moderation.Queries;
using Application.Rooms.Command;
using Application.Rooms.Core;
using Application.Tests.Activities;
using Application.Tests.Matchmaking;
using Domain.Chat;
using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;

namespace Application.Tests.Moderation;

public class ModerationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Guest_can_report_block_and_mute_another_participant()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        var target = guest.Guest.PublicId;

        await harness.Report.ExecuteAsync(
            host.RawToken,
            new ReportRequest(target, created.PublicId, "spam", "Repeated the same line.")
        );
        await harness.Block.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(target, created.PublicId)
        );
        await harness.Mute.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(target, created.PublicId)
        );

        Assert.Single(harness.Moderation.Reports);
        Assert.Empty(Assert.Single(harness.Moderation.Reports).Context);
        Assert.Single(harness.Moderation.Blocks);
        Assert.Single(harness.Moderation.Mutes);
        Assert.Contains(harness.Moderation.Audit, eventItem => eventItem.Action == AuditActions.Report);
        Assert.Contains(harness.Moderation.Audit, eventItem => eventItem.Action == AuditActions.Block);
        Assert.Contains(harness.Moderation.Audit, eventItem => eventItem.Action == AuditActions.Mute);
    }

    [Fact]
    public async Task Block_hides_the_blocked_guest_from_the_blocker_room_view()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Send.ExecuteAsync(guest.RawToken, created.PublicId, "hello maple");
        await harness.Send.ExecuteAsync(host.RawToken, created.PublicId, "hello rio");
        await harness.Block.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );

        var blockerView = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);
        var blockedView = await harness.Snapshot.ExecuteAsync(guest.RawToken, created.PublicId);

        Assert.DoesNotContain(
            blockerView.Participants,
            participant => participant.PublicId == guest.Guest.PublicId
        );
        Assert.DoesNotContain(blockerView.Messages, message => message.Body == "hello maple");
        Assert.DoesNotContain(
            blockedView.Messages,
            message => message.SenderPublicId == host.Guest.PublicId
        );
        Assert.Equal(2, blockerView.Room.Occupancy);
    }

    [Fact]
    public async Task Host_kick_is_authorized_and_blocks_rejoin()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var stranger = await harness.OnboardAsync("Nell", "cat");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Join.ExecuteAsync(stranger.RawToken, created.PublicId);

        await Assert.ThrowsAsync<RoomAccessDeniedException>(() =>
            harness.Kick.ExecuteAsync(guest.RawToken, created.PublicId, stranger.Guest.PublicId)
        );
        var kicked = await harness.Kick.ExecuteAsync(
            host.RawToken,
            created.PublicId,
            guest.Guest.PublicId
        );

        Assert.Equal(guest.Guest.PublicId, kicked.PublicId);
        await Assert.ThrowsAsync<RoomBannedException>(() =>
            harness.Join.ExecuteAsync(guest.RawToken, created.PublicId)
        );
        Assert.Contains(harness.Moderation.Audit, eventItem => eventItem.Action == AuditActions.Kick);
    }

    [Fact]
    public async Task Host_mute_stops_the_participant_from_sending()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);

        await harness.HostMute.ExecuteAsync(host.RawToken, created.PublicId, guest.Guest.PublicId);
        var guestSnapshot = await harness.Snapshot.ExecuteAsync(guest.RawToken, created.PublicId);
        var hostSnapshot = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);

        Assert.True(guestSnapshot.IsMuted);
        Assert.False(hostSnapshot.IsMuted);
        await Assert.ThrowsAsync<RoomMutedException>(() =>
            harness.Send.ExecuteAsync(guest.RawToken, created.PublicId, "still here")
        );
    }

    [Fact]
    public async Task Duplicate_reports_for_the_same_target_are_ignored()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        var request = new ReportRequest(
            guest.Guest.PublicId,
            created.PublicId,
            "spam",
            "Repeated the same line."
        );

        await harness.Report.ExecuteAsync(host.RawToken, request);
        await harness.Report.ExecuteAsync(host.RawToken, request);

        Assert.Single(harness.Moderation.Reports);
    }

    [Fact]
    public async Task Report_stores_nearby_chat_when_messages_existed()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Send.ExecuteAsync(guest.RawToken, created.PublicId, "you are awful");
        await harness.Send.ExecuteAsync(host.RawToken, created.PublicId, "please stop");

        await harness.Report.ExecuteAsync(
            host.RawToken,
            new ReportRequest(guest.Guest.PublicId, created.PublicId, "harassment", null)
        );

        var report = Assert.Single(harness.Moderation.Reports);
        Assert.Equal(2, report.Context.Count);
        Assert.Equal("you are awful", report.Context[0].Body);
        Assert.Equal(guest.Guest.PublicId, report.Context[0].SenderPublicId);
        Assert.Equal("Rio", report.Context[0].SenderNickname);
        Assert.Equal("please stop", report.Context[1].Body);
        Assert.Contains(harness.Moderation.Audit, eventItem => eventItem.Action == AuditActions.Report);
        Assert.Null(typeof(ModerationAuditEvent).GetProperty("Body"));
    }

    [Fact]
    public async Task Report_keeps_the_last_nearby_messages_only()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        for (var index = 1; index <= ModerationLimits.MaxSnapshotMessages + 3; index++)
        {
            await harness.Send.ExecuteAsync(guest.RawToken, created.PublicId, $"line {index}");
        }

        await harness.Report.ExecuteAsync(
            host.RawToken,
            new ReportRequest(guest.Guest.PublicId, created.PublicId, "spam", null)
        );

        var report = Assert.Single(harness.Moderation.Reports);
        Assert.Equal(ModerationLimits.MaxSnapshotMessages, report.Context.Count);
        Assert.Equal("line 4", report.Context[0].Body);
        Assert.Equal($"line {ModerationLimits.MaxSnapshotMessages + 3}", report.Context[^1].Body);
    }

    [Fact]
    public async Task Report_snapshot_remains_after_ordinary_chat_retention_hides_the_messages()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Send.ExecuteAsync(guest.RawToken, created.PublicId, "keep this for review");
        await harness.Report.ExecuteAsync(
            host.RawToken,
            new ReportRequest(guest.Guest.PublicId, created.PublicId, "hate", null)
        );

        harness.Clock.Advance(MessageLimits.PublicInactivity);
        var room = Assert.Single(harness.Rooms.Rooms);
        var retained = await harness.History.PruneAndListAsync(room, harness.Clock.GetUtcNow());
        var report = Assert.Single(harness.Moderation.Reports);

        Assert.DoesNotContain(retained, message => message.Body == "keep this for review");
        Assert.Contains(report.Context, message => message.Body == "keep this for review");
    }

    [Fact]
    public async Task Unblock_restores_messages_and_participants_for_both_guests()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Send.ExecuteAsync(guest.RawToken, created.PublicId, "hello maple");
        await harness.Send.ExecuteAsync(host.RawToken, created.PublicId, "hello rio");
        await harness.Block.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );

        await harness.Unblock.ExecuteAsync(host.RawToken, guest.Guest.PublicId);
        var blockerView = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);
        var blockedView = await harness.Snapshot.ExecuteAsync(guest.RawToken, created.PublicId);

        Assert.Contains(
            blockerView.Participants,
            participant => participant.PublicId == guest.Guest.PublicId
        );
        Assert.Contains(blockerView.Messages, message => message.Body == "hello maple");
        Assert.Contains(
            blockedView.Participants,
            participant => participant.PublicId == host.Guest.PublicId
        );
        Assert.Contains(blockedView.Messages, message => message.Body == "hello rio");
        var audit = Assert.Single(
            harness.Moderation.Audit,
            eventItem => eventItem.Action == AuditActions.Unblock
        );
        Assert.Null(audit.RoomId);
    }

    [Fact]
    public async Task Unblock_keeps_guests_hidden_while_the_other_block_remains()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Block.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );
        await harness.Block.ExecuteAsync(
            guest.RawToken,
            new ModerationTargetRequest(host.Guest.PublicId, created.PublicId)
        );

        await harness.Unblock.ExecuteAsync(host.RawToken, guest.Guest.PublicId);
        var view = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);

        Assert.Single(harness.Moderation.Blocks);
        Assert.Empty(await harness.ListBlocked.ExecuteAsync(host.RawToken));
        Assert.Single(await harness.ListBlocked.ExecuteAsync(guest.RawToken));
        Assert.DoesNotContain(
            view.Participants,
            participant => participant.PublicId == guest.Guest.PublicId
        );
    }

    [Fact]
    public async Task Unblock_keeps_a_guest_hidden_while_a_mute_remains()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Block.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );
        await harness.Mute.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );

        await harness.Unblock.ExecuteAsync(host.RawToken, guest.Guest.PublicId);
        var view = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);

        Assert.DoesNotContain(
            view.Participants,
            participant => participant.PublicId == guest.Guest.PublicId
        );
    }

    [Fact]
    public async Task Blocked_guest_cannot_remove_or_see_the_block()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Block.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );

        await harness.Unblock.ExecuteAsync(guest.RawToken, host.Guest.PublicId);
        await harness.Unblock.ExecuteAsync(guest.RawToken, guest.Guest.PublicId);

        Assert.Single(harness.Moderation.Blocks);
        Assert.Empty(await harness.ListBlocked.ExecuteAsync(guest.RawToken));
        Assert.DoesNotContain(
            harness.Moderation.Audit,
            eventItem => eventItem.Action == AuditActions.Unblock
        );
    }

    [Fact]
    public async Task Unblock_ignores_unknown_and_unblocked_guests()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");

        await harness.Unblock.ExecuteAsync(host.RawToken, "gst_unknown");
        await harness.Unblock.ExecuteAsync(host.RawToken, guest.Guest.PublicId);

        Assert.Empty(harness.Moderation.Audit);
    }

    [Fact]
    public async Task Unblock_and_block_list_require_an_active_guest()
    {
        var harness = CreateHarness();

        await Assert.ThrowsAsync<GuestSessionInactiveException>(() =>
            harness.Unblock.ExecuteAsync(null, "gst_unknown")
        );
        await Assert.ThrowsAsync<GuestSessionInactiveException>(() =>
            harness.ListBlocked.ExecuteAsync(null)
        );
    }

    [Fact]
    public async Task Unmute_restores_messages_and_participants()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Send.ExecuteAsync(guest.RawToken, created.PublicId, "hello maple");
        await harness.Mute.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );
        var mutedView = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);

        await harness.Unmute.ExecuteAsync(host.RawToken, created.PublicId, guest.Guest.PublicId);
        var view = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);

        Assert.DoesNotContain(mutedView.Messages, message => message.Body == "hello maple");
        Assert.Contains(view.Messages, message => message.Body == "hello maple");
        Assert.Contains(
            view.Participants,
            participant => participant.PublicId == guest.Guest.PublicId
        );
        var audit = Assert.Single(
            harness.Moderation.Audit,
            eventItem => eventItem.Action == AuditActions.Unmute
        );
        Assert.Equal(Assert.Single(harness.Rooms.Rooms).Id, audit.RoomId);
    }

    [Fact]
    public async Task Unmute_keeps_a_guest_hidden_while_a_block_remains()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Mute.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );
        await harness.Block.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );

        await harness.Unmute.ExecuteAsync(host.RawToken, created.PublicId, guest.Guest.PublicId);
        var view = await harness.Snapshot.ExecuteAsync(host.RawToken, created.PublicId);

        Assert.Empty(harness.Moderation.Mutes);
        Assert.DoesNotContain(
            view.Participants,
            participant => participant.PublicId == guest.Guest.PublicId
        );
    }

    [Fact]
    public async Task Unmute_leaves_the_mute_in_another_room()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        var other = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Coffee hangout", "public", 8)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, other.PublicId);
        await harness.Mute.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );
        await harness.Mute.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, other.PublicId)
        );

        await harness.Unmute.ExecuteAsync(host.RawToken, created.PublicId, guest.Guest.PublicId);

        Assert.Single(harness.Moderation.Mutes);
        Assert.Empty(await harness.ListMuted.ExecuteAsync(host.RawToken, created.PublicId));
        Assert.Single(await harness.ListMuted.ExecuteAsync(host.RawToken, other.PublicId));
    }

    [Fact]
    public async Task Unmute_leaves_a_host_mute_in_place()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Mute.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );
        await harness.HostMute.ExecuteAsync(host.RawToken, created.PublicId, guest.Guest.PublicId);

        await harness.Unmute.ExecuteAsync(host.RawToken, created.PublicId, guest.Guest.PublicId);

        Assert.Empty(harness.Moderation.Mutes);
        Assert.Single(harness.Moderation.HostMutes);
        await Assert.ThrowsAsync<RoomMutedException>(() =>
            harness.Send.ExecuteAsync(guest.RawToken, created.PublicId, "still muted")
        );
    }

    [Fact]
    public async Task Muted_guest_cannot_remove_or_see_the_mute()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);
        await harness.Mute.ExecuteAsync(
            host.RawToken,
            new ModerationTargetRequest(guest.Guest.PublicId, created.PublicId)
        );

        await harness.Unmute.ExecuteAsync(guest.RawToken, created.PublicId, host.Guest.PublicId);
        await harness.Unmute.ExecuteAsync(guest.RawToken, created.PublicId, guest.Guest.PublicId);

        Assert.Single(harness.Moderation.Mutes);
        Assert.Empty(await harness.ListMuted.ExecuteAsync(guest.RawToken, created.PublicId));
        Assert.DoesNotContain(
            harness.Moderation.Audit,
            eventItem => eventItem.Action == AuditActions.Unmute
        );
    }

    [Fact]
    public async Task Unmute_ignores_unknown_rooms_and_unknown_or_unmuted_guests()
    {
        var harness = CreateHarness();
        var host = await harness.OnboardAsync("Maple", "fox");
        var guest = await harness.OnboardAsync("Rio", "bear");
        var created = await harness.CreateRoom.ExecuteAsync(
            host.RawToken,
            new CreateRoomRequest("Late night hangout", "public", 12)
        );
        await harness.Join.ExecuteAsync(guest.RawToken, created.PublicId);

        await harness.Unmute.ExecuteAsync(host.RawToken, "rm_unknown", guest.Guest.PublicId);
        await harness.Unmute.ExecuteAsync(host.RawToken, created.PublicId, "gst_unknown");
        await harness.Unmute.ExecuteAsync(host.RawToken, created.PublicId, guest.Guest.PublicId);

        Assert.DoesNotContain(
            harness.Moderation.Audit,
            eventItem => eventItem.Action == AuditActions.Unmute
        );
    }

    [Fact]
    public async Task Unmute_and_mute_list_require_an_active_guest()
    {
        var harness = CreateHarness();

        await Assert.ThrowsAsync<GuestSessionInactiveException>(() =>
            harness.Unmute.ExecuteAsync(null, "rm_unknown", "gst_unknown")
        );
        await Assert.ThrowsAsync<GuestSessionInactiveException>(() =>
            harness.ListMuted.ExecuteAsync(null, "rm_unknown")
        );
    }

    private static Harness CreateHarness()
    {
        var guests = new InMemoryGuestSessionStore();
        var rooms = new InMemoryRoomStore();
        var messages = new InMemoryMessageStore();
        var history = new ChatHistory(messages, guests);
        var presence = new InMemoryRoomPresence();
        var moderation = new InMemoryModerationStore(guests.Sessions);
        var guestTokens = new GuestTokenService();
        var roomTokens = new RoomTokenService();
        var clock = new AdjustableTimeProvider(Now);
        var lookup = new GuestSessionLookup(guests, guestTokens, clock);
        var access = new RoomAccess(rooms, clock);
        var safety = new RoomSafety(moderation, guests, rooms);
        var shared = new SharedRoom(guests, access);
        var audit = new AuditWriter(moderation, clock);
        var membership = new RoomMembership(rooms, safety, clock);
        return new Harness(
            guests,
            rooms,
            moderation,
            history,
            clock,
            new Application.Guests.Command.CreateSession(guests, guestTokens, lookup, clock),
            new Application.Guests.Command.AttestAge(guests, lookup, clock),
            new Application.Guests.Command.UpdateProfile(guests, lookup, clock),
            new CreateRoom(rooms, lookup, roomTokens, clock),
            new JoinPublicRoom(rooms, lookup, access, membership),
            new ReportParticipant(moderation, lookup, shared, history, guests, audit, clock),
            new BlockParticipant(moderation, lookup, shared, audit, clock),
            new UnblockParticipant(moderation, guests, rooms, lookup, audit),
            new ListBlockedGuests(moderation, lookup),
            new MuteParticipant(moderation, lookup, shared, audit, clock),
            new UnmuteParticipant(moderation, guests, rooms, lookup, audit),
            new ListMutedGuests(moderation, lookup, access),
            new KickParticipant(
                rooms,
                moderation,
                lookup,
                access,
                shared,
                audit,
                new AbandonActivity(new UnusedActivitySessionStore(), rooms, clock),
                clock
            ),
            new HostMuteParticipant(rooms, lookup, access, shared, audit, moderation, clock),
            new SendRoomMessage(messages, lookup, access, safety, clock),
            new GetRoomSnapshot(
                rooms,
                guests,
                presence,
                lookup,
                access,
                history,
                new AcceptMatch(
                    new UnusedMatchmakingStore(),
                    new UnusedMatchLobby(),
                    new MatchmakingSettings()
                ),
                safety,
                clock
            )
        );
    }

    private sealed class Harness
    {
        public Harness(
            InMemoryGuestSessionStore guests,
            InMemoryRoomStore rooms,
            InMemoryModerationStore moderation,
            ChatHistory history,
            AdjustableTimeProvider clock,
            Application.Guests.Command.CreateSession createSession,
            Application.Guests.Command.AttestAge attestAge,
            Application.Guests.Command.UpdateProfile updateProfile,
            CreateRoom createRoom,
            JoinPublicRoom join,
            ReportParticipant report,
            BlockParticipant block,
            UnblockParticipant unblock,
            ListBlockedGuests listBlocked,
            MuteParticipant mute,
            UnmuteParticipant unmute,
            ListMutedGuests listMuted,
            KickParticipant kick,
            HostMuteParticipant hostMute,
            SendRoomMessage send,
            GetRoomSnapshot snapshot
        )
        {
            Guests = guests;
            Rooms = rooms;
            Moderation = moderation;
            History = history;
            Clock = clock;
            CreateSession = createSession;
            AttestAge = attestAge;
            UpdateProfile = updateProfile;
            CreateRoom = createRoom;
            Join = join;
            Report = report;
            Block = block;
            Unblock = unblock;
            ListBlocked = listBlocked;
            Mute = mute;
            Unmute = unmute;
            ListMuted = listMuted;
            Kick = kick;
            HostMute = hostMute;
            Send = send;
            Snapshot = snapshot;
        }

        public InMemoryGuestSessionStore Guests { get; }
        public InMemoryRoomStore Rooms { get; }
        public InMemoryModerationStore Moderation { get; }
        public ChatHistory History { get; }
        public AdjustableTimeProvider Clock { get; }
        public Application.Guests.Command.CreateSession CreateSession { get; }
        public Application.Guests.Command.AttestAge AttestAge { get; }
        public Application.Guests.Command.UpdateProfile UpdateProfile { get; }
        public CreateRoom CreateRoom { get; }
        public JoinPublicRoom Join { get; }
        public ReportParticipant Report { get; }
        public BlockParticipant Block { get; }
        public UnblockParticipant Unblock { get; }
        public ListBlockedGuests ListBlocked { get; }
        public MuteParticipant Mute { get; }
        public UnmuteParticipant Unmute { get; }
        public ListMutedGuests ListMuted { get; }
        public KickParticipant Kick { get; }
        public HostMuteParticipant HostMute { get; }
        public SendRoomMessage Send { get; }
        public GetRoomSnapshot Snapshot { get; }

        public async Task<GuestSessionIssue> OnboardAsync(string nickname, string avatarId)
        {
            var issued = await CreateSession.ExecuteAsync(null);
            await AttestAge.ExecuteAsync(issued.RawToken);
            await UpdateProfile.ExecuteAsync(
                issued.RawToken,
                new GuestProfileUpdate(nickname, avatarId)
            );
            var session = Guests.Sessions.Single(item => item.PublicId == issued.Guest.PublicId);
            return issued with { Guest = GuestSessionLookup.ToProfile(session) };
        }
    }

    private sealed class AdjustableTimeProvider : TimeProvider
    {
        private DateTimeOffset _now;

        public AdjustableTimeProvider(DateTimeOffset now) => _now = now;

        public void Advance(TimeSpan duration) => _now += duration;

        public override DateTimeOffset GetUtcNow() => _now;
    }

    private sealed class InMemoryGuestSessionStore : IGuestSessionStore
    {
        public List<GuestSession> Sessions { get; } = [];

        public Task<GuestSession?> GetByTokenHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Sessions.FirstOrDefault(session => session.TokenHash == tokenHash));

        public Task<GuestSession?> GetByPublicIdAsync(
            string publicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Sessions.FirstOrDefault(session => session.PublicId == publicId));

        public Task<GuestSession?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Sessions.FirstOrDefault(session => session.Id == id));

        public Task AddAsync(GuestSession session, CancellationToken cancellationToken = default)
        {
            Sessions.Add(session);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryMessageStore : IMessageStore
    {
        private readonly List<Message> _messages = [];

        public Task AddAsync(Message message, CancellationToken cancellationToken = default)
        {
            _messages.Add(message);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Message>> ListByRoomAsync(
            Guid roomId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<Message>>(
                _messages.Where(message => message.RoomId == roomId).ToList()
            );

        public Task RemoveAsync(
            IReadOnlyList<Message> messages,
            CancellationToken cancellationToken = default
        )
        {
            foreach (var message in messages)
            {
                _messages.Remove(message);
            }

            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class InMemoryRoomPresence : IRoomPresence
    {
        public Task JoinAsync(
            string connectionId,
            string roomPublicId,
            PresenceGuest guest,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task RefreshAsync(
            string connectionId,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task<PresenceLeave?> LeaveConnectionAsync(
            string connectionId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<PresenceLeave?>(null);

        public Task<IReadOnlyList<string>> ListConnectionIdsAsync(
            string roomPublicId,
            string guestPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyList<string>> ListRoomConnectionIdsAsync(
            string roomPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyList<RoomConnection>> ListRoomConnectionsAsync(
            string roomPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<RoomConnection>>([]);

        public Task<IReadOnlyList<PresenceGuest>> ListAsync(
            string roomPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<PresenceGuest>>([]);

        public Task SetTypingAsync(
            string roomPublicId,
            PresenceGuest guest,
            bool typing,
            CancellationToken cancellationToken = default
        ) => Task.CompletedTask;

        public Task<IReadOnlyList<PresenceGuest>> ListTypingAsync(
            string roomPublicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<PresenceGuest>>([]);
    }

    private sealed class InMemoryRoomStore : IRoomStore
    {
        public List<Room> Rooms { get; } = [];
        public List<RoomParticipant> Participants { get; } = [];
        public List<RoomInvitation> Invites { get; } = [];

        public Task<Room?> GetByPublicIdAsync(
            string publicId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Rooms.FirstOrDefault(room => room.PublicId == publicId));

        public Task<Room?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Rooms.FirstOrDefault(room => room.Id == id));

        public Task<IReadOnlyList<Room>> ListActivePublicAsync(
            DateTimeOffset now,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<Room>>(
                Rooms.Where(room => room.Type == RoomType.Public && room.Status == RoomStatus.Active).ToList()
            );

        public Task<IReadOnlyList<Room>> ListActiveForGuestAsync(
            Guid guestSessionId,
            DateTimeOffset now,
            CancellationToken cancellationToken = default
        ) => Task.FromResult<IReadOnlyList<Room>>([]);

        public Task AddRoomAsync(Room room, CancellationToken cancellationToken = default)
        {
            Rooms.Add(room);
            return Task.CompletedTask;
        }

        public Task AddParticipantAsync(
            RoomParticipant participant,
            CancellationToken cancellationToken = default
        )
        {
            Participants.Add(participant);
            return Task.CompletedTask;
        }

        public Task AddInvitationAsync(
            RoomInvitation invitation,
            CancellationToken cancellationToken = default
        )
        {
            Invites.Add(invitation);
            return Task.CompletedTask;
        }

        public Task<RoomParticipant?> GetActiveParticipantAsync(
            Guid roomId,
            Guid guestSessionId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(
                Participants.FirstOrDefault(participant =>
                    participant.RoomId == roomId
                    && participant.GuestSessionId == guestSessionId
                    && participant.IsActive
                )
            );

        public Task<IReadOnlyList<RoomParticipant>> ListActiveParticipantsAsync(
            Guid roomId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<RoomParticipant>>(
                Participants.Where(participant => participant.RoomId == roomId && participant.IsActive).ToList()
            );

        public Task<int> CountActiveParticipantsAsync(
            Guid roomId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult(
                Participants.Count(participant => participant.RoomId == roomId && participant.IsActive)
            );

        public Task<IReadOnlyDictionary<Guid, int>> CountActiveParticipantsAsync(
            IReadOnlyCollection<Guid> roomIds,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyDictionary<Guid, int>>(
                roomIds.ToDictionary(
                    id => id,
                    id => Participants.Count(participant => participant.RoomId == id && participant.IsActive)
                )
            );

        public Task<RoomInvitation?> GetInvitationByTokenHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(Invites.FirstOrDefault(invitation => invitation.TokenHash == tokenHash));

        public Task<IReadOnlyList<RoomInvitation>> ListInvitationsAsync(
            Guid roomId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<RoomInvitation>>(
                Invites.Where(invitation => invitation.RoomId == roomId).ToList()
            );

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> work,
            CancellationToken cancellationToken = default
        ) => work(cancellationToken);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}

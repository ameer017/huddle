using Application.Guests.Core;
using Application.Moderation.Command;
using Application.Moderation.Core;
using Application.Rooms.Core;
using Application.Tests.Activities;
using Domain.Guests;
using Domain.Rooms;

namespace Application.Tests.Moderation;

public class ModerationServiceTests
{
    private const string RoomOne = "rm_one";
    private const string RoomTwo = "rm_two";

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    private readonly InMemoryGuestSessionStore _guests = new();
    private readonly InMemoryRoomStore _rooms = new();
    private readonly InMemoryModerationStore _moderation = new();
    private readonly GuestTokenService _tokens = new();
    private readonly GuestSession _maple;
    private readonly GuestSession _kojo;
    private readonly BlockGuest _block;
    private readonly UnblockGuest _unblock;
    private readonly MuteGuest _mute;
    private readonly UnmuteGuest _unmute;

    public ModerationServiceTests()
    {
        var clock = new AdjustableTimeProvider(Now);
        var sessions = new GuestSessionLookup(_guests, _tokens, clock);
        var peers = new RoomPeers(_rooms, _guests, new RoomAccess(_rooms, clock));
        _block = new BlockGuest(_rooms, _moderation, sessions, peers, clock);
        _unblock = new UnblockGuest(_rooms, _moderation, _guests, sessions);
        _mute = new MuteGuest(_rooms, _moderation, sessions, peers, clock);
        _unmute = new UnmuteGuest(_rooms, _moderation, sessions, peers);

        _maple = AddGuest("maple");
        _kojo = AddGuest("kojo");
        AddRoom(RoomOne, _maple, _kojo);
        AddRoom(RoomTwo, _maple, _kojo);
    }

    [Fact]
    public async Task Block_is_stored_once_when_repeated()
    {
        await _block.ExecuteAsync("maple", RoomOne, _kojo.PublicId);
        await _block.ExecuteAsync("maple", RoomTwo, _kojo.PublicId);

        var block = Assert.Single(_moderation.Blocks);
        Assert.Equal(_maple.Id, block.BlockerGuestSessionId);
        Assert.Equal(_kojo.Id, block.BlockedGuestSessionId);
        Assert.Equal(Now, block.CreatedAt);
    }

    [Fact]
    public async Task Unblock_removes_only_the_callers_block()
    {
        await _block.ExecuteAsync("maple", RoomOne, _kojo.PublicId);
        await _block.ExecuteAsync("kojo", RoomOne, _maple.PublicId);

        await _unblock.ExecuteAsync("maple", _kojo.PublicId);

        Assert.Equal(_kojo.Id, Assert.Single(_moderation.Blocks).BlockerGuestSessionId);
    }

    [Theory]
    [InlineData("maple")]
    [InlineData("kojo")]
    public async Task Unblock_works_after_either_guest_leaves_every_room(string leaver)
    {
        await _block.ExecuteAsync("maple", RoomOne, _kojo.PublicId);
        var leaverId = leaver == "maple" ? _maple.Id : _kojo.Id;
        foreach (
            var participant in _rooms.Participants.Where(participant =>
                participant.GuestSessionId == leaverId
            )
        )
        {
            participant.Leave(Now);
        }

        await _unblock.ExecuteAsync("maple", _kojo.PublicId);

        Assert.Empty(_moderation.Blocks);
    }

    [Fact]
    public async Task Unblocking_an_unknown_guest_changes_nothing()
    {
        await _block.ExecuteAsync("maple", RoomOne, _kojo.PublicId);

        await _unblock.ExecuteAsync("maple", "gst_unknown");

        Assert.Single(_moderation.Blocks);
    }

    [Fact]
    public async Task Mute_is_stored_once_per_room()
    {
        await _mute.ExecuteAsync("maple", RoomOne, _kojo.PublicId);
        await _mute.ExecuteAsync("maple", RoomOne, _kojo.PublicId);
        await _mute.ExecuteAsync("maple", RoomTwo, _kojo.PublicId);

        Assert.Equal(
            _rooms.Rooms.Select(room => room.Id),
            _moderation.Mutes.Select(mute => mute.RoomId)
        );
        Assert.All(_moderation.Mutes, mute => Assert.Equal(_kojo.Id, mute.MutedGuestSessionId));
        Assert.All(_moderation.Mutes, mute => Assert.Equal(_maple.Id, mute.MutedByGuestSessionId));
    }

    [Fact]
    public async Task Unmute_leaves_the_mute_in_another_room()
    {
        await _mute.ExecuteAsync("maple", RoomOne, _kojo.PublicId);
        await _mute.ExecuteAsync("maple", RoomTwo, _kojo.PublicId);

        await _unmute.ExecuteAsync("maple", RoomOne, _kojo.PublicId);

        Assert.Equal(_rooms.Rooms[1].Id, Assert.Single(_moderation.Mutes).RoomId);
    }

    [Fact]
    public async Task Undoing_something_that_was_never_set_changes_nothing()
    {
        await _unblock.ExecuteAsync("maple", _kojo.PublicId);
        await _unmute.ExecuteAsync("maple", RoomOne, _kojo.PublicId);

        Assert.Empty(_moderation.Blocks);
        Assert.Empty(_moderation.Mutes);
    }

    [Fact]
    public async Task Caller_must_be_in_the_room()
    {
        AddGuest("nell");

        foreach (var action in Actions())
        {
            await Assert.ThrowsAsync<RoomNotFoundException>(() =>
                action("nell", RoomOne, _kojo.PublicId)
            );
        }

        Assert.Empty(_moderation.Blocks);
        Assert.Empty(_moderation.Mutes);
    }

    [Fact]
    public async Task Target_must_be_in_the_room()
    {
        var nell = AddGuest("nell");

        foreach (var action in Actions())
        {
            await Assert.ThrowsAsync<ParticipantNotFoundException>(() =>
                action("maple", RoomOne, nell.PublicId)
            );
            await Assert.ThrowsAsync<ParticipantNotFoundException>(() =>
                action("maple", RoomOne, "gst_unknown")
            );
        }

        Assert.Empty(_moderation.Blocks);
        Assert.Empty(_moderation.Mutes);
    }

    [Theory]
    [InlineData("maple", typeof(RoomNotFoundException))]
    [InlineData("kojo", typeof(ParticipantNotFoundException))]
    public async Task Guest_who_left_no_longer_counts_as_in_the_room(
        string leaver,
        Type expectedError
    )
    {
        var leaverId = leaver == "maple" ? _maple.Id : _kojo.Id;
        _rooms
            .Participants.Single(participant =>
                participant.RoomId == _rooms.Rooms[0].Id && participant.GuestSessionId == leaverId
            )
            .Leave(Now);

        foreach (var action in Actions())
        {
            await Assert.ThrowsAsync(
                expectedError,
                () => action("maple", RoomOne, _kojo.PublicId)
            );
        }
    }

    [Fact]
    public async Task Guest_cannot_block_or_mute_themselves()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _block.ExecuteAsync("maple", RoomOne, _maple.PublicId)
        );
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _mute.ExecuteAsync("maple", RoomOne, _maple.PublicId)
        );
    }

    private IEnumerable<Func<string, string, string, Task>> Actions() =>
        [
            (token, room, target) => _block.ExecuteAsync(token, room, target),
            (token, room, target) => _mute.ExecuteAsync(token, room, target),
            (token, room, target) => _unmute.ExecuteAsync(token, room, target),
        ];

    private GuestSession AddGuest(string name)
    {
        var guest = new GuestSession(Now, Guid.NewGuid(), $"gst_{name}", _tokens.HashToken(name));
        guest.AttestAge(Now);
        guest.Onboard(Now, name, "fox");
        _guests.Sessions.Add(guest);
        return guest;
    }

    private void AddRoom(string publicId, GuestSession host, GuestSession member)
    {
        var room = new Room(
            Now,
            Guid.NewGuid(),
            publicId,
            RoomType.Public,
            "Public hangout",
            12,
            host.Id
        );
        _rooms.Rooms.Add(room);
        _rooms.Participants.Add(
            new RoomParticipant(Now, Guid.NewGuid(), room.Id, host.Id, RoomRole.Host)
        );
        _rooms.Participants.Add(
            new RoomParticipant(Now, Guid.NewGuid(), room.Id, member.Id, RoomRole.Member)
        );
    }
}

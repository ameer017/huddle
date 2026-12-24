using Domain.Rooms;

namespace Domain.Tests.Rooms;

public class RoomTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid RoomId = Guid.Parse("22222222-2222-4222-8222-222222222201");
    private static readonly Guid HostId = Guid.Parse("11111111-1111-4111-8111-111111111101");

    [Fact]
    public void Constructor_creates_an_active_public_room()
    {
        var room = CreatePublic();

        Assert.Equal(RoomId, room.Id);
        Assert.Equal("rm_late-night", room.PublicId);
        Assert.Equal(RoomType.Public, room.Type);
        Assert.Equal(RoomVisibility.Public, room.Visibility);
        Assert.Equal("Late night hangout", room.Title);
        Assert.Equal(12, room.Capacity);
        Assert.Equal(HostId, room.HostGuestSessionId);
        Assert.Equal(RoomStatus.Active, room.Status);
        Assert.Equal(Now, room.CreatedAt);
        Assert.Equal(Now.AddHours(24), room.ExpiresAt);
        Assert.Null(room.ClosedAt);
        Assert.Equal(1, room.Version);
        Assert.True(room.IsActive(Now));
        Assert.False(room.IsPrivate);
    }

    [Fact]
    public void Constructor_creates_a_private_room()
    {
        var room = CreatePrivate();

        Assert.Equal(RoomType.Private, room.Type);
        Assert.Equal(RoomVisibility.Private, room.Visibility);
        Assert.Equal(8, room.Capacity);
        Assert.True(room.IsPrivate);
    }

    [Fact]
    public void Constructor_trims_public_id_and_title()
    {
        var room = new Room(
            Now,
            RoomId,
            "  rm_late-night  ",
            RoomType.Public,
            "  Late night hangout  ",
            12,
            HostId
        );

        Assert.Equal("rm_late-night", room.PublicId);
        Assert.Equal("Late night hangout", room.Title);
    }

    [Fact]
    public void Constructor_rejects_a_matched_room()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Room(Now, RoomId, "rm_trivia", RoomType.Matched, "Trivia", 4, HostId)
        );

        Assert.Equal("type", error.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_rejects_a_blank_title(string title)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Room(Now, RoomId, "rm_late-night", RoomType.Public, title, 12, HostId)
        );

        Assert.Equal("title", error.ParamName);
    }

    [Fact]
    public void Constructor_rejects_a_title_over_sixty_characters()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Room(Now, RoomId, "rm_late-night", RoomType.Public, new string('a', 61), 12, HostId)
        );

        Assert.Equal("title", error.ParamName);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(17)]
    public void Constructor_rejects_capacity_outside_the_allowed_range(int capacity)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Room(Now, RoomId, "rm_late-night", RoomType.Public, "Late night hangout", capacity, HostId)
        );

        Assert.Equal("capacity", error.ParamName);
    }

    [Fact]
    public void EnsureJoinable_rejects_a_full_room()
    {
        var room = CreatePublic();

        var error = Assert.Throws<InvalidOperationException>(() => room.EnsureJoinable(Now, 12));

        Assert.Equal("Room is full.", error.Message);
    }

    [Fact]
    public void EnsureJoinable_rejects_an_expired_room()
    {
        var room = CreatePublic();

        var error = Assert.Throws<InvalidOperationException>(() =>
            room.EnsureJoinable(Now.AddHours(24), 1)
        );

        Assert.Equal("Room is not available.", error.Message);
        Assert.Equal(RoomStatus.Expired, room.Status);
    }

    [Fact]
    public void Close_marks_a_private_room_closed()
    {
        var room = CreatePrivate();

        room.Close(Now);

        Assert.Equal(RoomStatus.Closed, room.Status);
        Assert.Equal(Now, room.ClosedAt);
        Assert.Equal(2, room.Version);
        Assert.False(room.IsActive(Now));
    }

    [Fact]
    public void Close_rejects_a_public_room()
    {
        var room = CreatePublic();

        var error = Assert.Throws<InvalidOperationException>(() => room.Close(Now));

        Assert.Equal("Only private or matched rooms can be closed.", error.Message);
    }

    [Fact]
    public void CreateMatched_creates_a_private_matched_room_without_a_host()
    {
        var activityId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
        var room = Room.CreateMatched(Now, RoomId, "rm_trivia-1", activityId, "Trivia Battle", 4);

        Assert.Equal(RoomType.Matched, room.Type);
        Assert.Equal(RoomVisibility.Private, room.Visibility);
        Assert.Equal(activityId, room.ActivityId);
        Assert.Null(room.HostGuestSessionId);
        Assert.Equal(4, room.Capacity);
        Assert.True(room.IsPrivate);
        Assert.True(room.IsMatched);
        Assert.True(room.IsActive(Now));
    }

    [Fact]
    public void CreateMatched_rejects_an_empty_activity()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            Room.CreateMatched(Now, RoomId, "rm_trivia-1", Guid.Empty, "Trivia Battle", 4)
        );

        Assert.Equal("activityId", error.ParamName);
    }

    [Fact]
    public void Close_marks_a_matched_room_closed()
    {
        var room = Room.CreateMatched(
            Now,
            RoomId,
            "rm_trivia-1",
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1"),
            "Trivia Battle",
            4
        );

        room.Close(Now);

        Assert.Equal(RoomStatus.Closed, room.Status);
        Assert.Equal(Now, room.ClosedAt);
    }

    private static Room CreatePublic() =>
        new(Now, RoomId, "rm_late-night", RoomType.Public, "Late night hangout", 12, HostId);

    private static Room CreatePrivate() =>
        new(Now, RoomId, "rm_friends", RoomType.Private, "Pax and friends", 8, HostId);
}

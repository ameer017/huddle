using Domain.Chat;
using Domain.Rooms;

namespace Domain.Tests.Chat;

public class MessageRetentionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid HostId = Guid.Parse("11111111-1111-4111-8111-111111111101");

    [Fact]
    public void Public_messages_expire_after_a_day_of_inactivity()
    {
        var room = PublicRoom();
        var message = new Message(Now, Guid.NewGuid(), room.Id, HostId, "hello");

        Assert.True(MessageRetention.IsRetained(message, room, Now.AddHours(23), Now));
        Assert.False(MessageRetention.IsRetained(message, room, Now.AddHours(24), Now));
    }

    [Fact]
    public void Public_messages_never_outlive_seven_days()
    {
        var room = PublicRoom();
        var message = new Message(Now, Guid.NewGuid(), room.Id, HostId, "hello");
        var lastActivity = Now.AddDays(7);

        Assert.False(MessageRetention.IsRetained(message, room, Now.AddDays(7), lastActivity));
    }

    [Fact]
    public void Private_messages_remain_until_a_day_after_room_expiry()
    {
        var room = PrivateRoom();
        var message = new Message(Now, Guid.NewGuid(), room.Id, HostId, "hello");

        Assert.True(MessageRetention.IsRetained(message, room, room.ExpiresAt.AddHours(23), Now));
        Assert.False(MessageRetention.IsRetained(message, room, room.ExpiresAt.AddHours(24), Now));
    }

    private static Room PublicRoom() =>
        new(Now, Guid.NewGuid(), "rm_public", RoomType.Public, "Public hangout", 12, HostId);

    private static Room PrivateRoom() =>
        new(Now, Guid.NewGuid(), "rm_private", RoomType.Private, "Private hangout", 8, HostId);
}

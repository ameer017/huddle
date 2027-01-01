using Domain.Moderation;

namespace Domain.Tests.Moderation;

public class UserMuteTests
{
    private const string MuteId = "99999999-9999-4999-8999-999999999902";
    private const string RoomId = "22222222-2222-4222-8222-222222222201";
    private const string MutedId = "11111111-1111-4111-8111-111111111104";
    private const string MutedById = "11111111-1111-4111-8111-111111111101";
    private const string EmptyId = "00000000-0000-0000-0000-000000000000";

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_stores_who_muted_whom_in_which_room()
    {
        var mute = CreateMute(MuteId, RoomId, MutedId, MutedById);

        Assert.Equal(Guid.Parse(MuteId), mute.Id);
        Assert.Equal(Guid.Parse(RoomId), mute.RoomId);
        Assert.Equal(Guid.Parse(MutedId), mute.MutedGuestSessionId);
        Assert.Equal(Guid.Parse(MutedById), mute.MutedByGuestSessionId);
        Assert.Equal(Now, mute.CreatedAt);
    }

    [Theory]
    [InlineData(EmptyId, RoomId, MutedId, MutedById, "id")]
    [InlineData(MuteId, EmptyId, MutedId, MutedById, "roomId")]
    [InlineData(MuteId, RoomId, EmptyId, MutedById, "mutedGuestSessionId")]
    [InlineData(MuteId, RoomId, MutedId, EmptyId, "mutedByGuestSessionId")]
    public void Constructor_rejects_a_missing_id(
        string id,
        string roomId,
        string mutedId,
        string mutedById,
        string expectedParameter
    )
    {
        var error = Assert.Throws<ArgumentException>(() =>
            CreateMute(id, roomId, mutedId, mutedById)
        );

        Assert.Equal(expectedParameter, error.ParamName);
    }

    [Fact]
    public void Guest_cannot_mute_themselves()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            CreateMute(MuteId, RoomId, MutedId, MutedId)
        );

        Assert.StartsWith("Guests cannot mute themselves.", error.Message);
    }

    private static UserMute CreateMute(
        string id,
        string roomId,
        string mutedId,
        string mutedById
    ) =>
        new(Now, Guid.Parse(id), Guid.Parse(roomId), Guid.Parse(mutedId), Guid.Parse(mutedById));
}

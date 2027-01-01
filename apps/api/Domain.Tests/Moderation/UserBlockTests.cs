using Domain.Moderation;

namespace Domain.Tests.Moderation;

public class UserBlockTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid BlockerId = Guid.Parse("11111111-1111-4111-8111-111111111105");
    private static readonly Guid BlockedId = Guid.Parse("11111111-1111-4111-8111-111111111108");

    [Fact]
    public void Constructor_stores_who_blocked_whom_and_when()
    {
        var block = new UserBlock(Now, BlockerId, BlockedId);

        Assert.Equal(BlockerId, block.BlockerGuestSessionId);
        Assert.Equal(BlockedId, block.BlockedGuestSessionId);
        Assert.Equal(Now, block.CreatedAt);
    }

    [Fact]
    public void Constructor_rejects_a_missing_blocker()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new UserBlock(Now, Guid.Empty, BlockedId)
        );

        Assert.Equal("blockerGuestSessionId", error.ParamName);
    }

    [Fact]
    public void Constructor_rejects_a_missing_blocked_guest()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new UserBlock(Now, BlockerId, Guid.Empty)
        );

        Assert.Equal("blockedGuestSessionId", error.ParamName);
    }

    [Fact]
    public void Guest_cannot_block_themselves()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new UserBlock(Now, BlockerId, BlockerId)
        );

        Assert.StartsWith("Guests cannot block themselves.", error.Message);
    }
}

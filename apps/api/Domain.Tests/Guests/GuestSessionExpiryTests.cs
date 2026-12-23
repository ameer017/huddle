using Domain.Guests;

namespace Domain.Tests.Guests;

public class GuestSessionExpiryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void AbsoluteExpiresAt_adds_30_days()
    {
        var absoluteExpiresAt = GuestSessionExpiry.AbsoluteExpiresAt(Now);

        Assert.Equal(Now.AddDays(30), absoluteExpiresAt);
    }

    [Fact]
    public void IdleExpiresAt_adds_7_days()
    {
        var absoluteExpiresAt = Now.AddDays(30);

        var idleExpiresAt = GuestSessionExpiry.IdleExpiresAt(Now, absoluteExpiresAt);

        Assert.Equal(Now.AddDays(7), idleExpiresAt);
    }

    [Fact]
    public void IdleExpiresAt_caps_at_absolute_expiry()
    {
        var absoluteExpiresAt = Now.AddDays(3);

        var idleExpiresAt = GuestSessionExpiry.IdleExpiresAt(Now, absoluteExpiresAt);

        Assert.Equal(absoluteExpiresAt, idleExpiresAt);
    }

    [Fact]
    public void HasExpired_is_true_when_idle_or_absolute_expiry_has_passed()
    {
        var idleExpiresAt = Now.AddDays(7);
        var absoluteExpiresAt = Now.AddDays(30);

        Assert.False(GuestSessionExpiry.HasExpired(Now, idleExpiresAt, absoluteExpiresAt));
        Assert.True(GuestSessionExpiry.HasExpired(idleExpiresAt, idleExpiresAt, absoluteExpiresAt));
        Assert.True(GuestSessionExpiry.HasExpired(absoluteExpiresAt, idleExpiresAt, absoluteExpiresAt));
    }
}

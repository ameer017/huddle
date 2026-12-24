using Domain.Rooms;

namespace Domain.Tests.Rooms;

public class RoomInvitationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void IsValid_accepts_an_unexpired_invitation()
    {
        var invitation = CreateInvitation();

        Assert.True(invitation.IsValid(Now));
        Assert.Equal(0, invitation.UseCount);
    }

    [Fact]
    public void IsValid_rejects_an_expired_invitation()
    {
        var invitation = CreateInvitation();

        Assert.False(invitation.IsValid(Now.AddHours(24)));
    }

    [Fact]
    public void RecordUse_increments_until_max_uses()
    {
        var invitation = CreateInvitation(maxUses: 1);

        invitation.RecordUse(Now);

        Assert.Equal(1, invitation.UseCount);
        Assert.False(invitation.IsValid(Now));
    }

    [Fact]
    public void Revoke_makes_the_invitation_invalid()
    {
        var invitation = CreateInvitation();

        invitation.Revoke(Now);

        Assert.False(invitation.IsValid(Now));
        Assert.Equal(Now, invitation.RevokedAt);
    }

    private static RoomInvitation CreateInvitation(int? maxUses = null) =>
        new(
            Guid.Parse("44444444-4444-4444-8444-444444444401"),
            Guid.Parse("22222222-2222-4222-8222-222222222203"),
            "invite-hash",
            Guid.Parse("11111111-1111-4111-8111-111111111105"),
            Now.AddHours(24),
            maxUses
        );
}

using Domain.Guests;

namespace Domain.Tests.Guests;

public class GuestSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid SessionId = Guid.Parse("11111111-1111-4111-8111-111111111101");

    [Fact]
    public void Constructor_sets_an_active_session_with_the_expiry_window()
    {
        var session = CreateSession();

        Assert.Equal(SessionId, session.Id);
        Assert.Equal("gst_maple", session.PublicId);
        Assert.Equal("token-hash", session.TokenHash);
        Assert.Equal(GuestSessionStatus.Active, session.Status);
        Assert.Equal(Now, session.CreatedAt);
        Assert.Equal(Now, session.LastSeenAt);
        Assert.Equal(Now.AddDays(7), session.IdleExpiresAt);
        Assert.Equal(Now.AddDays(30), session.AbsoluteExpiresAt);
        Assert.Null(session.Nickname);
        Assert.Null(session.AvatarId);
        Assert.Null(session.RevokedAt);
        Assert.False(session.AgeAttested);
        Assert.True(session.IsActive(Now));
    }

    [Fact]
    public void Constructor_trims_public_id_and_token_hash()
    {
        var session = new GuestSession(Now, SessionId, "  gst_maple  ", "  token-hash  ");

        Assert.Equal("gst_maple", session.PublicId);
        Assert.Equal("token-hash", session.TokenHash);
    }

    [Fact]
    public void Constructor_rejects_an_empty_id()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new GuestSession(Now, Guid.Empty, "gst_maple", "token-hash")
        );

        Assert.Equal("id", error.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_rejects_a_blank_public_id(string publicId)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new GuestSession(Now, SessionId, publicId, "token-hash")
        );

        Assert.Equal("publicId", error.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_rejects_a_blank_token_hash(string tokenHash)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new GuestSession(Now, SessionId, "gst_maple", tokenHash)
        );

        Assert.Equal("tokenHash", error.ParamName);
    }

    [Fact]
    public void Onboard_stores_the_trimmed_nickname_and_avatar()
    {
        var session = CreateAttestedSession();

        session.Onboard(Now, "  Maple  ", "  fox  ");

        Assert.Equal("Maple", session.Nickname);
        Assert.Equal("fox", session.AvatarId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstu")]
    public void Onboard_rejects_an_invalid_nickname(string nickname)
    {
        var session = CreateAttestedSession();

        var error = Assert.Throws<ArgumentException>(() =>
            session.Onboard(Now, nickname, "fox")
        );

        Assert.Equal("nickname", error.ParamName);
        Assert.Null(session.Nickname);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Onboard_rejects_a_blank_avatar(string avatarId)
    {
        var session = CreateAttestedSession();

        var error = Assert.Throws<ArgumentException>(() =>
            session.Onboard(Now, "Maple", avatarId)
        );

        Assert.Equal("avatarId", error.ParamName);
        Assert.Null(session.AvatarId);
    }

    [Fact]
    public void Onboard_rejects_an_unknown_avatar()
    {
        var session = CreateAttestedSession();

        var error = Assert.Throws<ArgumentException>(() =>
            session.Onboard(Now, "Maple", "avatar-01")
        );

        Assert.Equal("avatarId", error.ParamName);
        Assert.Null(session.AvatarId);
    }

    [Fact]
    public void Onboard_rejects_a_session_without_age_attestation()
    {
        var session = CreateSession();

        var error = Assert.Throws<InvalidOperationException>(() =>
            session.Onboard(Now, "Maple", "fox")
        );

        Assert.Equal("Age attestation is required.", error.Message);
        Assert.Null(session.Nickname);
        Assert.Null(session.AvatarId);
    }

    [Fact]
    public void Onboard_rejects_an_expired_session()
    {
        var session = CreateAttestedSession();
        var expiredAt = session.IdleExpiresAt;

        var error = Assert.Throws<InvalidOperationException>(() =>
            session.Onboard(expiredAt, "Maple", "fox")
        );

        Assert.Equal("Guest session is not active.", error.Message);
        Assert.Null(session.Nickname);
    }

    [Fact]
    public void Renew_slides_idle_expiry_and_updates_last_seen()
    {
        var session = CreateSession();
        var later = Now.AddDays(2);

        session.Renew(later);

        Assert.Equal(later, session.LastSeenAt);
        Assert.Equal(later.AddDays(7), session.IdleExpiresAt);
        Assert.Equal(Now.AddDays(30), session.AbsoluteExpiresAt);
    }

    [Fact]
    public void Renew_does_not_slide_idle_expiry_past_absolute_expiry()
    {
        var session = CreateSession();
        var nearAbsoluteExpiry = Now.AddDays(28);

        session.Renew(Now.AddDays(6));
        session.Renew(Now.AddDays(12));
        session.Renew(Now.AddDays(18));
        session.Renew(Now.AddDays(24));
        session.Renew(nearAbsoluteExpiry);

        Assert.Equal(session.AbsoluteExpiresAt, session.IdleExpiresAt);
    }

    [Fact]
    public void Renew_rejects_a_revoked_session()
    {
        var session = CreateSession();
        session.Revoke(Now);

        Assert.Throws<InvalidOperationException>(() => session.Renew(Now.AddHours(1)));
        Assert.Equal(Now, session.LastSeenAt);
    }

    [Fact]
    public void IsActive_is_false_after_idle_expiry()
    {
        var session = CreateSession();

        Assert.False(session.IsActive(session.IdleExpiresAt));
    }

    [Fact]
    public void Expire_marks_an_idle_session_expired()
    {
        var session = CreateSession();

        session.Expire(session.IdleExpiresAt);

        Assert.Equal(GuestSessionStatus.Expired, session.Status);
        Assert.False(session.IsActive(session.IdleExpiresAt));
    }

    [Fact]
    public void Expire_leaves_a_valid_session_active()
    {
        var session = CreateSession();

        session.Expire(Now);

        Assert.Equal(GuestSessionStatus.Active, session.Status);
        Assert.True(session.IsActive(Now));
    }

    [Fact]
    public void Expire_leaves_a_revoked_session_revoked()
    {
        var session = CreateSession();
        session.Revoke(Now);

        session.Expire(session.IdleExpiresAt);

        Assert.Equal(GuestSessionStatus.Revoked, session.Status);
        Assert.Equal(Now, session.RevokedAt);
    }

    [Fact]
    public void Revoke_sets_status_and_revoked_at()
    {
        var session = CreateSession();

        session.Revoke(Now);

        Assert.Equal(GuestSessionStatus.Revoked, session.Status);
        Assert.Equal(Now, session.RevokedAt);
        Assert.False(session.IsActive(Now));
    }

    [Fact]
    public void Revoke_keeps_the_original_revoked_at_on_a_second_call()
    {
        var session = CreateSession();
        session.Revoke(Now);

        session.Revoke(Now.AddHours(1));

        Assert.Equal(Now, session.RevokedAt);
    }

    [Fact]
    public void Revoke_can_revoke_an_expired_session()
    {
        var session = CreateSession();
        session.Expire(session.IdleExpiresAt);

        session.Revoke(session.IdleExpiresAt);

        Assert.Equal(GuestSessionStatus.Revoked, session.Status);
        Assert.Equal(session.IdleExpiresAt, session.RevokedAt);
    }

    [Fact]
    public void AttestAge_sets_the_flag_on_an_active_session()
    {
        var session = CreateSession();

        session.AttestAge(Now);

        Assert.True(session.AgeAttested);
    }

    [Fact]
    public void AttestAge_rejects_an_expired_session()
    {
        var session = CreateSession();

        Assert.Throws<InvalidOperationException>(() => session.AttestAge(session.IdleExpiresAt));
        Assert.False(session.AgeAttested);
    }

    private static GuestSession CreateSession() =>
        new(Now, SessionId, "gst_maple", "token-hash");

    private static GuestSession CreateAttestedSession()
    {
        var session = CreateSession();
        session.AttestAge(Now);
        return session;
    }
}

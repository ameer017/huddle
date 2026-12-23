using System;

namespace Domain.Guests;

public class GuestSession
{
    public Guid Id { get; set; }
    public string PublicId { get; set; }
    public string TokenHash { get; set; }
    public string? Nickname { get; set; } = null;
    public string? AvatarId { get; set; } = null;

    public GuestSessionStatus Status { get; set; } = GuestSessionStatus.Active;

    public Guid? LinkedUserId { get; set; } = null;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset IdleExpiresAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset AbsoluteExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; } = null;

    public GuestSession(DateTimeOffset now, Guid id, string publicId, string tokenHash)
    {
        CreatedAt = now;
        LastSeenAt = now;
        AbsoluteExpiresAt = GuestSessionExpiry.AbsoluteExpiresAt(now);
        IdleExpiresAt = GuestSessionExpiry.IdleExpiresAt(now, AbsoluteExpiresAt);
        Status = GuestSessionStatus.Active;
        this.Id = id;
        this.PublicId = publicId;
        this.TokenHash = tokenHash;
    }

    public void Onboard(string nickname, string avatarId)
    {
        if (string.IsNullOrWhiteSpace(nickname))
        {
            throw new ArgumentException("Nickname is required.", nameof(nickname));
        }

        if (string.IsNullOrWhiteSpace(avatarId))
        {
            throw new ArgumentException("Avatar is required.", nameof(avatarId));
        }

        var trimmedNickname = nickname.Trim();
        var trimmedAvatarId = avatarId.Trim();
        var nicknameLength = trimmedNickname.Length;

        if (nicknameLength < 3 || nicknameLength > 20)
        {
            throw new ArgumentException("Nickname must be 3 to 20 characters.", nameof(nickname));
        }

        Nickname = trimmedNickname;
        AvatarId = trimmedAvatarId;
    }

    public void Renew(DateTimeOffset now)
    {
        LastSeenAt = now;
        IdleExpiresAt = GuestSessionExpiry.IdleExpiresAt(now, AbsoluteExpiresAt);
    }

    public void Revoke(DateTimeOffset now)
    {
        Status = GuestSessionStatus.Revoked;
        RevokedAt = now;
    }

    public void Expire()
    {
        Status = GuestSessionStatus.Expired;
    }
}

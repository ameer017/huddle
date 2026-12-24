using System;

namespace Domain.Guests;

public class GuestSession
{
    public Guid Id { get; private set; }
    public string PublicId { get; private set; }
    public string TokenHash { get; private set; }
    public string? Nickname { get; private set; } = null;
    public string? AvatarId { get; private set; } = null;

    public GuestSessionStatus Status { get; private set; } = GuestSessionStatus.Active;

    public Guid? LinkedUserId { get; set; } = null;

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset IdleExpiresAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }
    public DateTimeOffset AbsoluteExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; } = null;

    public bool AgeAttested { get; private set; } = false;

    public GuestSession(DateTimeOffset now, Guid id, string publicId, string tokenHash)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }
        if (string.IsNullOrWhiteSpace(publicId))
        {
            throw new ArgumentException("Public Id is required.", nameof(publicId));
        }
        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new ArgumentException("Token Hash cannot be blank.", nameof(tokenHash));
        }
        var trimmedPublicId = publicId.Trim();
        var trimmedTokenHash = tokenHash.Trim();
        CreatedAt = now;
        LastSeenAt = now;
        AbsoluteExpiresAt = GuestSessionExpiry.AbsoluteExpiresAt(now);
        IdleExpiresAt = GuestSessionExpiry.IdleExpiresAt(now, AbsoluteExpiresAt);
        Status = GuestSessionStatus.Active;
        this.Id = id;
        this.PublicId = trimmedPublicId;
        this.TokenHash = trimmedTokenHash;
    }

    private GuestSession()
    {
        PublicId = null!;
        TokenHash = null!;
    }

    public bool IsActive(DateTimeOffset now)
    {
        return Status == GuestSessionStatus.Active
            && RevokedAt is null
            && !GuestSessionExpiry.HasExpired(now, IdleExpiresAt, AbsoluteExpiresAt);
    }

    public void AttestAge(DateTimeOffset now)
    {
        if (!IsActive(now))
        {
            throw new InvalidOperationException("Guest session is not active.");
        }

        AgeAttested = true;
    }

    public void Onboard(DateTimeOffset now, string nickname, string avatarId)
    {
        if (!IsActive(now))
        {
            throw new InvalidOperationException("Guest session is not active.");
        }

        if (!AgeAttested)
        {
            throw new InvalidOperationException("Age attestation is required.");
        }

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

        if (!GuestAvatars.IsAllowed(trimmedAvatarId))
        {
            throw new ArgumentException("Avatar is not allowed.", nameof(avatarId));
        }

        Nickname = trimmedNickname;
        AvatarId = trimmedAvatarId;
    }

    public void Renew(DateTimeOffset now)
    {
        if (!IsActive(now))
        {
            throw new InvalidOperationException("Guest session is not active.");
        }

        LastSeenAt = now;
        IdleExpiresAt = GuestSessionExpiry.IdleExpiresAt(now, AbsoluteExpiresAt);
    }

    public void Revoke(DateTimeOffset now)
    {
        if (Status == GuestSessionStatus.Revoked)
        {
            return;
        }

        Status = GuestSessionStatus.Revoked;
        RevokedAt = now;
    }

    public void Expire(DateTimeOffset now)
    {
        if (
            Status == GuestSessionStatus.Active
            && GuestSessionExpiry.HasExpired(now, IdleExpiresAt, AbsoluteExpiresAt)
        )
        {
            Status = GuestSessionStatus.Expired;
        }
    }
}

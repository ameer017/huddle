namespace Domain.Guests;

public static class GuestSessionExpiry
{
    public static readonly TimeSpan IdleLifetime = TimeSpan.FromDays(7);
    public static readonly TimeSpan AbsoluteLifetime = TimeSpan.FromDays(30);

    public static DateTimeOffset AbsoluteExpiresAt(DateTimeOffset createdAt) =>
        createdAt + AbsoluteLifetime;

    public static DateTimeOffset IdleExpiresAt(DateTimeOffset now, DateTimeOffset absoluteExpiresAt)
    {
        var idleExpiresAt = now + IdleLifetime;
        return idleExpiresAt <= absoluteExpiresAt ? idleExpiresAt : absoluteExpiresAt;
    }

    public static bool HasExpired(
        DateTimeOffset now,
        DateTimeOffset idleExpiresAt,
        DateTimeOffset absoluteExpiresAt
    ) => now >= idleExpiresAt || now >= absoluteExpiresAt;
}

namespace Domain.Chat;

public static class PresenceLimits
{
    public static readonly TimeSpan ConnectionTtl = TimeSpan.FromSeconds(45);
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(15);
}

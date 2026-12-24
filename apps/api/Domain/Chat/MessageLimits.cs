namespace Domain.Chat;

public static class MessageLimits
{
    public const int MinBodyLength = 1;
    public const int MaxBodyLength = 500;
    public const int RecentMessageCount = 50;
    public static readonly TimeSpan PublicInactivity = TimeSpan.FromHours(24);
    public static readonly TimeSpan PublicMaximum = TimeSpan.FromDays(7);
    public static readonly TimeSpan PrivateAfterExpiry = TimeSpan.FromHours(24);
    public static readonly TimeSpan TypingTtl = TimeSpan.FromSeconds(8);
}

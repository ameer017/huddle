namespace Domain.Moderation;

public static class ModerationLimits
{
    public const int MaxDetailsLength = 1000;
    public const int MaxSnapshotMessages = 20;
    public static readonly TimeSpan FloodBlock = TimeSpan.FromSeconds(60);
}

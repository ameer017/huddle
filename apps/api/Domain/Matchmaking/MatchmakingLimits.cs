namespace Domain.Matchmaking;

public static class MatchmakingLimits
{
    public const int MinInterestKeyLength = 1;
    public const int MaxInterestKeyLength = 32;
    public const int MaxInterestCount = 8;
    public static readonly TimeSpan QueueTtl = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan DisconnectGrace = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan SmallerGroupWait = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan AcceptWindow = TimeSpan.FromSeconds(20);

    public static readonly IReadOnlyList<string> Languages = ["en", "fr", "pt", "es", "ar"];

    public static bool IsSupportedLanguage(string language) =>
        Languages.Contains(language, StringComparer.Ordinal);
}

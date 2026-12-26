namespace Domain.Presence;

public static class LobbyPresenceLimits
{
    public static readonly TimeSpan Ttl = TimeSpan.FromSeconds(45);
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(15);
    public const int MaxListed = 48;
}

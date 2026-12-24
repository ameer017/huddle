namespace Application.Matchmaking.Core;

public sealed class MatchmakingUnavailableException : Exception
{
    public MatchmakingUnavailableException()
        : base("Matchmaking is unavailable.") { }
}

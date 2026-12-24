using Domain.Matchmaking;

namespace Application.Matchmaking.Core;

public sealed class MatchmakingSettings
{
    public TimeSpan QueueTtl { get; init; } = MatchmakingLimits.QueueTtl;
    public TimeSpan DisconnectGrace { get; init; } = MatchmakingLimits.DisconnectGrace;
    public TimeSpan SmallerGroupWait { get; init; } = MatchmakingLimits.SmallerGroupWait;
    public TimeSpan AcceptWindow { get; init; } = MatchmakingLimits.AcceptWindow;
    public TimeSpan LockTtl { get; init; } = TimeSpan.FromSeconds(5);
    public bool WorkerEnabled { get; init; } = true;
    public TimeSpan WorkerInterval { get; init; } = TimeSpan.FromMilliseconds(500);
}

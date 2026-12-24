namespace Domain.Matchmaking;

public interface IMatchQueueLock : IAsyncDisposable
{
    string QueueKey { get; }
}

using Domain.Activities;

namespace Application.Tests.Activities;

internal sealed class UnusedActivitySessionStore : IActivitySessionStore
{
    public Task<ActivitySession?> GetByRoomIdAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<ActivitySession?>(null);

    public Task<ActivitySession?> GetOpenByRoomIdAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<ActivitySession?>(null);

    public Task<IReadOnlyList<ActivitySession>> ListLiveAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<ActivitySession>>([]);

    public Task<IReadOnlyList<ActivityParticipant>> ListParticipantsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<ActivityParticipant>>([]);

    public Task<IReadOnlyList<ActivityRound>> ListRoundsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<ActivityRound>>([]);

    public Task<IReadOnlyList<ActivityResponse>> ListResponsesAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<ActivityResponse>>([]);

    public Task AddSessionAsync(ActivitySession session, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task AddParticipantAsync(
        ActivityParticipant participant,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task AddRoundAsync(ActivityRound round, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task AddResponseAsync(
        ActivityResponse response,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default
    ) => work(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

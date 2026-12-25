namespace Domain.Activities;

public interface IActivitySessionStore
{
    Task<ActivitySession?> GetByRoomIdAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    );

    Task<ActivitySession?> GetOpenByRoomIdAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<ActivitySession>> ListLiveAsync(
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<ActivityParticipant>> ListParticipantsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<ActivityRound>> ListRoundsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<ActivityResponse>> ListResponsesAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    );

    Task AddSessionAsync(ActivitySession session, CancellationToken cancellationToken = default);

    Task AddParticipantAsync(
        ActivityParticipant participant,
        CancellationToken cancellationToken = default
    );

    Task AddRoundAsync(ActivityRound round, CancellationToken cancellationToken = default);

    Task AddResponseAsync(ActivityResponse response, CancellationToken cancellationToken = default);

    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default
    );

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

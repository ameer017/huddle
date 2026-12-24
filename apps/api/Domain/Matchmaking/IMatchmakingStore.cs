namespace Domain.Matchmaking;

public interface IMatchmakingStore
{
    Task<MatchmakingTicket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<MatchmakingTicket?> GetOpenByGuestAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<MatchmakingTicket>> ListQueuedAsync(
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<MatchmakingTicket>> ListMatchedAsync(
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<MatchmakingPreference>> ListPreferencesAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default
    );

    Task AddTicketAsync(MatchmakingTicket ticket, CancellationToken cancellationToken = default);

    Task AddPreferenceAsync(
        MatchmakingPreference preference,
        CancellationToken cancellationToken = default
    );

    Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default
    );

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

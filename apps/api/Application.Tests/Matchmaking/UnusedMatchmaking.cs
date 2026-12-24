using Domain.Matchmaking;

namespace Application.Tests.Matchmaking;

internal sealed class UnusedMatchmakingStore : IMatchmakingStore
{
    public Task<MatchmakingTicket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult<MatchmakingTicket?>(null);

    public Task<MatchmakingTicket?> GetOpenByGuestAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<MatchmakingTicket?>(null);

    public Task<IReadOnlyList<MatchmakingTicket>> ListQueuedAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<MatchmakingTicket>>([]);

    public Task<IReadOnlyList<MatchmakingTicket>> ListMatchedAsync(
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<MatchmakingTicket>>([]);

    public Task<IReadOnlyList<MatchmakingPreference>> ListPreferencesAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<MatchmakingPreference>>([]);

    public Task AddTicketAsync(MatchmakingTicket ticket, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task AddPreferenceAsync(
        MatchmakingPreference preference,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default
    ) => work(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

internal sealed class UnusedMatchLobby : IMatchLobbyPresence
{
    public Task JoinAsync(
        string connectionId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task<MatchLobbyLeave?> LeaveAsync(
        string connectionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<MatchLobbyLeave?>(null);

    public Task<bool> HasConnectionAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(false);

    public Task StartGraceAsync(
        Guid guestSessionId,
        TimeSpan grace,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task ClearGraceAsync(Guid guestSessionId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<bool> HasGraceAsync(Guid guestSessionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task<IReadOnlyList<Guid>> ListGraceGuestsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    public Task MarkSeenAsync(Guid ticketId, TimeSpan ttl, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<bool> HasSeenAsync(Guid ticketId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public Task MarkLobbyUsedAsync(Guid guestSessionId, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<bool> HasUsedLobbyAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(false);

    public Task TouchRestAsync(
        Guid guestSessionId,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;

    public Task<bool> HasRestPresenceAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(false);
}

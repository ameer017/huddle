using System.Data;
using Domain.Matchmaking;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Matchmaking;

public class MatchmakingStore : IMatchmakingStore
{
    private readonly HuddleDbContext _context;

    public MatchmakingStore(HuddleDbContext context)
    {
        _context = context;
    }

    public Task<MatchmakingTicket?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default
    ) =>
        _context.MatchmakingTickets.FirstOrDefaultAsync(
            ticket => ticket.Id == id,
            cancellationToken
        );

    public Task<MatchmakingTicket?> GetOpenByGuestAsync(
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        _context.MatchmakingTickets.FirstOrDefaultAsync(
            ticket =>
                ticket.GuestSessionId == guestSessionId
                && (
                    ticket.Status == MatchmakingTicketStatus.Queued
                    || ticket.Status == MatchmakingTicketStatus.Matched
                ),
            cancellationToken
        );

    public async Task<IReadOnlyList<MatchmakingTicket>> ListQueuedAsync(
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .MatchmakingTickets.Where(ticket => ticket.Status == MatchmakingTicketStatus.Queued)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MatchmakingTicket>> ListMatchedAsync(
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .MatchmakingTickets.Where(ticket => ticket.Status == MatchmakingTicketStatus.Matched)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MatchmakingPreference>> ListPreferencesAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .MatchmakingPreferences.Where(preference => preference.TicketId == ticketId)
            .ToListAsync(cancellationToken);

    public async Task AddTicketAsync(
        MatchmakingTicket ticket,
        CancellationToken cancellationToken = default
    )
    {
        await _context.MatchmakingTickets.AddAsync(ticket, cancellationToken);
    }

    public async Task AddPreferenceAsync(
        MatchmakingPreference preference,
        CancellationToken cancellationToken = default
    )
    {
        await _context.MatchmakingPreferences.AddAsync(preference, cancellationToken);
    }

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default
    )
    {
        const int maxAttempts = 3;
        Exception? lastTransient = null;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken
            );

            try
            {
                await work(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return;
            }
            catch (Exception exception)
                when (attempt < maxAttempts && IsTransient(exception))
            {
                lastTransient = exception;
                await transaction.RollbackAsync(cancellationToken);
                _context.ChangeTracker.Clear();
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        throw lastTransient ?? new InvalidOperationException("Matchmaking update failed.");
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);

    private static bool IsTransient(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException or DbUpdateException)
            {
                return true;
            }

            if (current is SqliteException sqlite && sqlite.SqliteErrorCode is 5 or 6 or 19)
            {
                return true;
            }
        }

        return false;
    }
}

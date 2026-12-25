using System.Data;
using Domain.Activities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Activities;

public class ActivitySessionStore : IActivitySessionStore
{
    private readonly HuddleDbContext _context;

    public ActivitySessionStore(HuddleDbContext context)
    {
        _context = context;
    }

    public async Task<ActivitySession?> GetByRoomIdAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    )
    {
        var sessions = await _context
            .ActivitySessions.Where(session => session.RoomId == roomId)
            .ToListAsync(cancellationToken);
        return sessions.OrderByDescending(session => session.CreatedAt).FirstOrDefault();
    }

    public Task<ActivitySession?> GetOpenByRoomIdAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        _context.ActivitySessions.FirstOrDefaultAsync(
            session =>
                session.RoomId == roomId
                && (
                    session.Status == ActivitySessionStatus.Pending
                    || session.Status == ActivitySessionStatus.InProgress
                    || session.Status == ActivitySessionStatus.Revealing
                ),
            cancellationToken
        );

    public async Task<IReadOnlyList<ActivitySession>> ListLiveAsync(
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .ActivitySessions.Where(session =>
                session.Status == ActivitySessionStatus.InProgress
                || session.Status == ActivitySessionStatus.Revealing
            )
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ActivityParticipant>> ListParticipantsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .ActivityParticipants.Where(participant => participant.SessionId == sessionId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ActivityRound>> ListRoundsAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .ActivityRounds.Where(round => round.SessionId == sessionId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ActivityResponse>> ListResponsesAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default
    ) =>
        await _context
            .ActivityResponses.Where(response => response.SessionId == sessionId)
            .ToListAsync(cancellationToken);

    public async Task AddSessionAsync(
        ActivitySession session,
        CancellationToken cancellationToken = default
    )
    {
        await _context.ActivitySessions.AddAsync(session, cancellationToken);
    }

    public async Task AddParticipantAsync(
        ActivityParticipant participant,
        CancellationToken cancellationToken = default
    )
    {
        await _context.ActivityParticipants.AddAsync(participant, cancellationToken);
    }

    public async Task AddRoundAsync(
        ActivityRound round,
        CancellationToken cancellationToken = default
    )
    {
        await _context.ActivityRounds.AddAsync(round, cancellationToken);
    }

    public async Task AddResponseAsync(
        ActivityResponse response,
        CancellationToken cancellationToken = default
    )
    {
        await _context.ActivityResponses.AddAsync(response, cancellationToken);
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

        throw lastTransient ?? new InvalidOperationException("Activity update failed.");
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

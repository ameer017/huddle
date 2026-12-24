using System.Data;
using Domain.Rooms;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Rooms;

public class RoomStore : IRoomStore
{
    private readonly HuddleDbContext _context;

    public RoomStore(HuddleDbContext context)
    {
        _context = context;
    }

    public Task<Room?> GetByPublicIdAsync(
        string publicId,
        CancellationToken cancellationToken = default
    ) => _context.Rooms.FirstOrDefaultAsync(room => room.PublicId == publicId, cancellationToken);

    public Task<Room?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _context.Rooms.FirstOrDefaultAsync(room => room.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Room>> ListActivePublicAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        var rooms = await _context
            .Rooms.Where(room => room.Type == RoomType.Public && room.Status == RoomStatus.Active)
            .ToListAsync(cancellationToken);

        var expired = false;
        foreach (var room in rooms)
        {
            var previous = room.Status;
            room.RefreshStatus(now);
            expired |= room.Status != previous;
        }

        if (expired)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return rooms
            .Where(room => room.Status == RoomStatus.Active && room.ExpiresAt > now)
            .OrderByDescending(room => room.CreatedAt)
            .ToList();
    }

    public async Task<IReadOnlyList<Room>> ListActiveForGuestAsync(
        Guid guestSessionId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        var roomIds = await _context
            .RoomParticipants.Where(participant =>
                participant.GuestSessionId == guestSessionId && participant.LeftAt == null
            )
            .Select(participant => participant.RoomId)
            .ToListAsync(cancellationToken);
        if (roomIds.Count == 0)
        {
            return [];
        }

        var rooms = await _context
            .Rooms.Where(room => roomIds.Contains(room.Id) && room.Status == RoomStatus.Active)
            .ToListAsync(cancellationToken);

        var expired = false;
        foreach (var room in rooms)
        {
            var previous = room.Status;
            room.RefreshStatus(now);
            expired |= room.Status != previous;
        }

        if (expired)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return rooms
            .Where(room => room.Status == RoomStatus.Active && room.ExpiresAt > now)
            .OrderByDescending(room => room.CreatedAt)
            .ToList();
    }

    public async Task AddRoomAsync(Room room, CancellationToken cancellationToken = default)
    {
        await _context.Rooms.AddAsync(room, cancellationToken);
    }

    public async Task AddParticipantAsync(
        RoomParticipant participant,
        CancellationToken cancellationToken = default
    )
    {
        await _context.RoomParticipants.AddAsync(participant, cancellationToken);
    }

    public async Task AddInvitationAsync(
        RoomInvitation invitation,
        CancellationToken cancellationToken = default
    )
    {
        await _context.RoomInvitations.AddAsync(invitation, cancellationToken);
    }

    public Task<RoomParticipant?> GetActiveParticipantAsync(
        Guid roomId,
        Guid guestSessionId,
        CancellationToken cancellationToken = default
    ) =>
        _context.RoomParticipants.FirstOrDefaultAsync(
            participant =>
                participant.RoomId == roomId
                && participant.GuestSessionId == guestSessionId
                && participant.LeftAt == null,
            cancellationToken
        );

    public async Task<IReadOnlyList<RoomParticipant>> ListActiveParticipantsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    )
    {
        var participants = await _context
            .RoomParticipants.Where(participant =>
                participant.RoomId == roomId && participant.LeftAt == null
            )
            .ToListAsync(cancellationToken);

        return participants.OrderBy(participant => participant.JoinedAt).ToList();
    }

    public Task<int> CountActiveParticipantsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    ) =>
        _context.RoomParticipants.CountAsync(
            participant => participant.RoomId == roomId && participant.LeftAt == null,
            cancellationToken
        );

    public async Task<IReadOnlyDictionary<Guid, int>> CountActiveParticipantsAsync(
        IReadOnlyCollection<Guid> roomIds,
        CancellationToken cancellationToken = default
    )
    {
        if (roomIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        return await _context
            .RoomParticipants.Where(participant =>
                roomIds.Contains(participant.RoomId) && participant.LeftAt == null
            )
            .GroupBy(participant => participant.RoomId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
    }

    public Task<RoomInvitation?> GetInvitationByTokenHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default
    ) =>
        _context.RoomInvitations.FirstOrDefaultAsync(
            invitation => invitation.TokenHash == tokenHash,
            cancellationToken
        );

    public async Task<IReadOnlyList<RoomInvitation>> ListInvitationsAsync(
        Guid roomId,
        CancellationToken cancellationToken = default
    )
    {
        return await _context
            .RoomInvitations.Where(invitation => invitation.RoomId == roomId)
            .ToListAsync(cancellationToken);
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

        throw lastTransient ?? new InvalidOperationException("Room update failed.");
    }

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

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        _context.SaveChangesAsync(cancellationToken);
}

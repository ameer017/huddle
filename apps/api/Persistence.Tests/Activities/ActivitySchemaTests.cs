using Domain.Activities;
using Domain.Guests;
using Domain.Matchmaking;
using Domain.Rooms;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace Persistence.Tests.Activities;

public class ActivitySchemaTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-activities-{Guid.NewGuid():N}.db"
    );

    private HuddleDbContext _context = null!;

    public async Task InitializeAsync()
    {
        _context = CreateContext();
        await _context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        foreach (var path in new[] { _databasePath, $"{_databasePath}-shm", $"{_databasePath}-wal" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task Room_cannot_hold_two_open_activity_sessions()
    {
        var guest = await AddGuestAsync();
        var room = Room.CreateMatched(
            Now,
            Guid.NewGuid(),
            "rm_activity",
            ActivityCatalog.TriviaId,
            "Trivia Battle",
            2
        );
        _context.Rooms.Add(room);
        _context.ActivitySessions.Add(
            new ActivitySession(Now, Guid.NewGuid(), room.Id, ActivityCatalog.TriviaId)
        );
        await _context.SaveChangesAsync();

        _context.ActivitySessions.Add(
            new ActivitySession(Now, Guid.NewGuid(), room.Id, ActivityCatalog.TriviaId)
        );

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
        _ = guest;
    }

    private async Task<GuestSession> AddGuestAsync()
    {
        var guest = new GuestSession(Now, Guid.NewGuid(), "gst_activity", "hash-activity");
        _context.GuestSessions.Add(guest);
        await _context.SaveChangesAsync();
        return guest;
    }

    private HuddleDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<HuddleDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;
        return new HuddleDbContext(options);
    }
}

using Domain.Guests;
using Domain.Moderation;
using Domain.Rooms;
using Microsoft.EntityFrameworkCore;
using Persistence;
using Persistence.Moderation;

namespace Persistence.Tests.Moderation;

public class ModerationStoreTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-moderation-{Guid.NewGuid():N}.db"
    );

    private HuddleDbContext _context = null!;
    private ModerationStore _store = null!;

    public async Task InitializeAsync()
    {
        _context = CreateContext();
        await _context.Database.MigrateAsync();
        _store = new ModerationStore(_context);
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
    public async Task Block_pair_is_unique()
    {
        var blocker = await AddGuestAsync("gst_maple", "hash-maple");
        var blocked = await AddGuestAsync("gst_rio", "hash-rio");
        await _store.AddBlockAsync(new UserBlock(Now, Guid.NewGuid(), blocker.Id, blocked.Id));
        await _store.SaveChangesAsync();
        await _store.AddBlockAsync(new UserBlock(Now, Guid.NewGuid(), blocker.Id, blocked.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => _store.SaveChangesAsync());
    }

    [Fact]
    public async Task Report_is_stored_without_exposing_internal_ids_in_the_row_lookup()
    {
        var reporter = await AddGuestAsync("gst_maple", "hash-maple");
        var target = await AddGuestAsync("gst_rio", "hash-rio");
        var room = await AddRoomAsync(reporter);
        var report = new ModerationReport(
            Now,
            Guid.NewGuid(),
            reporter.Id,
            target.Id,
            room.Id,
            ReportReason.Harassment,
            "Kept interrupting."
        );

        await _store.AddReportAsync(report);
        await _store.SaveChangesAsync();

        var stored = Assert.Single(await _context.ModerationReports.ToListAsync());
        Assert.Equal(ReportReason.Harassment, stored.Reason);
        Assert.Equal("Kept interrupting.", stored.Details);
        Assert.Equal(ReportStatus.Open, stored.Status);
    }

    [Fact]
    public async Task Report_snapshot_survives_after_room_messages_are_removed()
    {
        var reporter = await AddGuestAsync("gst_maple", "hash-maple");
        var target = await AddGuestAsync("gst_rio", "hash-rio");
        var room = await AddRoomAsync(reporter);
        var report = new ModerationReport(
            Now,
            Guid.NewGuid(),
            reporter.Id,
            target.Id,
            room.Id,
            ReportReason.Harassment,
            null
        );
        report.CaptureContext(
            [
                new ModerationReportMessage(
                    Guid.NewGuid(),
                    report.Id,
                    0,
                    target.PublicId,
                    "rio",
                    "kept interrupting",
                    Now
                ),
            ]
        );
        _context.Messages.Add(new Domain.Chat.Message(Now, Guid.NewGuid(), room.Id, target.Id, "kept interrupting"));

        await _store.AddReportAsync(report);
        await _store.SaveChangesAsync();
        _context.Messages.RemoveRange(_context.Messages);
        await _context.SaveChangesAsync();

        var stored = await _store.GetReportAsync(reporter.Id, target.Id, room.Id);
        Assert.NotNull(stored);
        Assert.Equal("kept interrupting", Assert.Single(stored.Context).Body);
        Assert.Empty(await _context.Messages.ToListAsync());
    }

    private async Task<GuestSession> AddGuestAsync(string publicId, string tokenHash)
    {
        var guest = new GuestSession(Now, Guid.NewGuid(), publicId, tokenHash);
        guest.AttestAge(Now);
        guest.Onboard(Now, publicId[4..], "fox");
        _context.GuestSessions.Add(guest);
        await _context.SaveChangesAsync();
        return guest;
    }

    private async Task<Room> AddRoomAsync(GuestSession host)
    {
        var room = new Room(Now, Guid.NewGuid(), "rm_public", RoomType.Public, "Public hangout", 12, host.Id);
        _context.Rooms.Add(room);
        await _context.SaveChangesAsync();
        return room;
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

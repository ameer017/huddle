using Domain.Guests;
using Domain.Rooms;
using Microsoft.EntityFrameworkCore;
using Persistence;
using Persistence.Rooms;

namespace Persistence.Tests.Rooms;

public class RoomStoreTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-rooms-{Guid.NewGuid():N}.db"
    );

    private HuddleDbContext _context = null!;
    private RoomStore _store = null!;

    public async Task InitializeAsync()
    {
        _context = CreateContext();
        await _context.Database.MigrateAsync();
        _store = new RoomStore(_context);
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
    public async Task List_active_public_rooms_hides_private_and_expired_rooms()
    {
        var host = await AddGuestAsync("gst_maple", "hash-maple");
        var publicRoom = await AddRoomAsync(host, "rm_public", RoomType.Public, "Public hangout", 12);
        await AddRoomAsync(host, "rm_private", RoomType.Private, "Private hangout", 8);
        var expired = await AddRoomAsync(host, "rm_old", RoomType.Public, "Old hangout", 12);
        expired.RefreshStatus(Now.AddHours(24));
        await _store.SaveChangesAsync();

        var listed = await _store.ListActivePublicAsync(Now);

        Assert.Equal(publicRoom.PublicId, Assert.Single(listed).PublicId);
    }

    [Fact]
    public async Task Active_membership_is_unique_per_guest_and_room()
    {
        var host = await AddGuestAsync("gst_maple", "hash-maple");
        var room = await AddRoomAsync(host, "rm_public", RoomType.Public, "Public hangout", 12);
        await _store.AddParticipantAsync(
            new RoomParticipant(Now, Guid.NewGuid(), room.Id, host.Id, RoomRole.Member)
        );

        await Assert.ThrowsAsync<DbUpdateException>(() => _store.SaveChangesAsync());
    }

    [Fact]
    public async Task Concurrent_joins_cannot_exceed_capacity()
    {
        var host = await AddGuestAsync("gst_host", "hash-host");
        var first = await AddGuestAsync("gst_one", "hash-one");
        var second = await AddGuestAsync("gst_two", "hash-two");
        var room = await AddRoomAsync(host, "rm_small", RoomType.Public, "Small hangout", 2);

        var results = await Task.WhenAll(
            TryJoinAsync(room.PublicId, first.Id),
            TryJoinAsync(room.PublicId, second.Id)
        );

        Assert.Equal(1, results.Count(success => success));
        await using var fresh = CreateContext();
        var occupancy = await fresh.RoomParticipants.CountAsync(participant =>
            participant.RoomId == room.Id && participant.LeftAt == null
        );
        Assert.Equal(2, occupancy);
    }

    private async Task<bool> TryJoinAsync(string publicId, Guid guestSessionId)
    {
        await using var context = CreateContext();
        var store = new RoomStore(context);

        try
        {
            var joined = false;
            await store.ExecuteInTransactionAsync(async ct =>
            {
                var room = await store.GetByPublicIdAsync(publicId, ct);
                Assert.NotNull(room);
                var occupancy = await store.CountActiveParticipantsAsync(room.Id, ct);
                if (occupancy >= room.Capacity)
                {
                    return;
                }

                await store.AddParticipantAsync(
                    new RoomParticipant(Now, Guid.NewGuid(), room.Id, guestSessionId, RoomRole.Member),
                    ct
                );
                room.Touch();
                await store.SaveChangesAsync(ct);
                joined = true;
            });
            return joined;
        }
        catch (DbUpdateException)
        {
            return false;
        }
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

    private async Task<Room> AddRoomAsync(
        GuestSession host,
        string publicId,
        RoomType type,
        string title,
        int capacity
    )
    {
        var room = new Room(Now, Guid.NewGuid(), publicId, type, title, capacity, host.Id);
        await _store.AddRoomAsync(room);
        await _store.AddParticipantAsync(
            new RoomParticipant(Now, Guid.NewGuid(), room.Id, host.Id, RoomRole.Host)
        );
        await _store.SaveChangesAsync();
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

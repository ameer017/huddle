using Domain.Chat;
using Domain.Guests;
using Domain.Rooms;
using Microsoft.EntityFrameworkCore;
using Persistence;
using Persistence.Chat;
using Persistence.Rooms;

namespace Persistence.Tests.Chat;

public class MessageStoreTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-messages-{Guid.NewGuid():N}.db"
    );

    private HuddleDbContext _context = null!;
    private MessageStore _messages = null!;
    private RoomStore _rooms = null!;

    public async Task InitializeAsync()
    {
        _context = CreateContext();
        await _context.Database.MigrateAsync();
        _messages = new MessageStore(_context);
        _rooms = new RoomStore(_context);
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
    public async Task List_by_room_returns_only_that_room_messages()
    {
        var host = await AddGuestAsync();
        var first = await AddRoomAsync(host, "rm_one");
        var second = await AddRoomAsync(host, "rm_two");
        await _messages.AddAsync(new Message(Now, Guid.NewGuid(), first.Id, host.Id, "one"));
        await _messages.AddAsync(new Message(Now, Guid.NewGuid(), second.Id, host.Id, "two"));
        await _messages.SaveChangesAsync();

        var listed = await _messages.ListByRoomAsync(first.Id);

        Assert.Equal("one", Assert.Single(listed).Body);
    }

    private async Task<GuestSession> AddGuestAsync()
    {
        var guest = new GuestSession(Now, Guid.NewGuid(), "gst_maple", "hash-maple");
        guest.AttestAge(Now);
        guest.Onboard(Now, "Maple", "fox");
        _context.GuestSessions.Add(guest);
        await _context.SaveChangesAsync();
        return guest;
    }

    private async Task<Room> AddRoomAsync(GuestSession host, string publicId)
    {
        var room = new Room(Now, Guid.NewGuid(), publicId, RoomType.Public, "Public hangout", 12, host.Id);
        await _rooms.AddRoomAsync(room);
        await _rooms.AddParticipantAsync(
            new RoomParticipant(Now, Guid.NewGuid(), room.Id, host.Id, RoomRole.Host)
        );
        await _rooms.SaveChangesAsync();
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

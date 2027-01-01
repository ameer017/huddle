using Domain.Guests;
using Domain.Matchmaking;
using Domain.Moderation;
using Domain.Rooms;
using Microsoft.EntityFrameworkCore;
using Persistence;
using Persistence.Moderation;

namespace Persistence.Tests.Moderation;

public class ModerationStoreTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-moderation-{Guid.NewGuid():N}.db"
    );

    private HuddleDbContext _context = null!;
    private ModerationStore _store = null!;
    private GuestSession _maple = null!;
    private GuestSession _kojo = null!;
    private Room _room = null!;

    public async Task InitializeAsync()
    {
        _context = CreateContext();
        await _context.Database.MigrateAsync();
        _store = new ModerationStore(_context);
        _maple = AddGuest("maple");
        _kojo = AddGuest("kojo");
        _room = AddRoom("rm_one");
        await _context.SaveChangesAsync();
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
    public async Task Block_is_saved_for_the_blocker_only()
    {
        await AddBlockAsync(_maple, _kojo);

        var saved = await _store.GetBlockAsync(_maple.Id, _kojo.Id);
        var reverse = await _store.GetBlockAsync(_kojo.Id, _maple.Id);

        Assert.NotNull(saved);
        Assert.Equal(Now, saved.CreatedAt);
        Assert.Null(reverse);
    }

    [Fact]
    public async Task Same_guest_cannot_be_blocked_twice_by_one_guest()
    {
        await AddBlockAsync(_maple, _kojo);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddBlockAsync(_maple, _kojo));
    }

    [Fact]
    public async Task Two_guests_can_block_each_other()
    {
        await AddBlockAsync(_maple, _kojo);
        await AddBlockAsync(_kojo, _maple);

        Assert.Equal(2, await _context.UserBlocks.CountAsync());
    }

    [Fact]
    public async Task Removed_block_is_gone()
    {
        await AddBlockAsync(_maple, _kojo);
        var block = await _store.GetBlockAsync(_maple.Id, _kojo.Id);

        await _store.RemoveBlockAsync(block!);
        await _store.SaveChangesAsync();

        Assert.Null(await _store.GetBlockAsync(_maple.Id, _kojo.Id));
    }

    [Fact]
    public async Task Block_remains_after_a_room_is_deleted()
    {
        await AddBlockAsync(_maple, _kojo);

        await _context.Rooms.Where(room => room.Id == _room.Id).ExecuteDeleteAsync();

        Assert.NotNull(await _store.GetBlockAsync(_maple.Id, _kojo.Id));
    }

    [Fact]
    public async Task Mute_applies_to_one_room_and_one_muting_guest()
    {
        var otherRoom = AddRoom("rm_two");
        await AddMuteAsync(_room, _maple, _kojo);

        var saved = await _store.GetMuteAsync(_room.Id, _maple.Id, _kojo.Id);

        Assert.NotNull(saved);
        Assert.Equal(Now, saved.CreatedAt);
        Assert.Null(await _store.GetMuteAsync(otherRoom.Id, _maple.Id, _kojo.Id));
        Assert.Null(await _store.GetMuteAsync(_room.Id, _kojo.Id, _maple.Id));
    }

    [Fact]
    public async Task Same_guest_cannot_be_muted_twice_by_one_guest_in_a_room()
    {
        await AddMuteAsync(_room, _maple, _kojo);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddMuteAsync(_room, _maple, _kojo));
    }

    [Fact]
    public async Task Same_guest_can_be_muted_in_two_rooms()
    {
        var otherRoom = AddRoom("rm_two");
        await AddMuteAsync(_room, _maple, _kojo);
        await AddMuteAsync(otherRoom, _maple, _kojo);

        Assert.Equal(2, await _context.UserMutes.CountAsync());
    }

    [Fact]
    public async Task Removed_mute_is_gone()
    {
        await AddMuteAsync(_room, _maple, _kojo);
        var mute = await _store.GetMuteAsync(_room.Id, _maple.Id, _kojo.Id);

        await _store.RemoveMuteAsync(mute!);
        await _store.SaveChangesAsync();

        Assert.Null(await _store.GetMuteAsync(_room.Id, _maple.Id, _kojo.Id));
    }

    [Fact]
    public async Task Mutes_are_deleted_with_their_room()
    {
        await AddMuteAsync(_room, _maple, _kojo);

        await _context.Rooms.Where(room => room.Id == _room.Id).ExecuteDeleteAsync();

        Assert.Empty(await _context.UserMutes.AsNoTracking().ToListAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Blocks_and_mutes_are_deleted_with_either_guest(bool deleteTheTarget)
    {
        await AddBlockAsync(_maple, _kojo);
        await AddMuteAsync(_room, _maple, _kojo);
        var deletedId = deleteTheTarget ? _kojo.Id : _maple.Id;

        await _context.GuestSessions.Where(guest => guest.Id == deletedId).ExecuteDeleteAsync();

        Assert.Empty(await _context.UserBlocks.AsNoTracking().ToListAsync());
        Assert.Empty(await _context.UserMutes.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Hidden_guests_are_blocked_anywhere_or_muted_in_that_room_by_the_viewer()
    {
        var nell = AddGuest("nell");
        var rio = AddGuest("rio");
        var otherRoom = AddRoom("rm_two");
        await AddBlockAsync(_maple, _kojo);
        await AddMuteAsync(_room, _maple, _kojo);
        await AddMuteAsync(_room, _maple, nell);
        await AddBlockAsync(rio, _maple);

        var hidden = await _store.ListHiddenGuestsAsync(_room.Id, _maple.Id);
        var hiddenElsewhere = await _store.ListHiddenGuestsAsync(otherRoom.Id, _maple.Id);

        Assert.Equal(
            [new HiddenGuest(_kojo.Id, "gst_kojo"), new HiddenGuest(nell.Id, "gst_nell")],
            hidden.OrderBy(guest => guest.PublicId)
        );
        Assert.Equal(new HiddenGuest(_kojo.Id, "gst_kojo"), Assert.Single(hiddenElsewhere));
    }

    [Fact]
    public async Task Recipients_are_current_members_who_have_not_hidden_the_sender()
    {
        var nell = AddGuest("nell");
        var rio = AddGuest("rio");
        var otto = AddGuest("otto");
        var otherRoom = AddRoom("rm_two");
        foreach (var guest in new[] { _maple, _kojo, nell, rio, otto })
        {
            AddParticipant(_room, guest);
            AddParticipant(otherRoom, guest);
        }

        AddParticipant(_room, AddGuest("leaver")).Leave(Now);
        await AddBlockAsync(_maple, _kojo);
        await AddMuteAsync(_room, nell, _kojo);
        await AddBlockAsync(_kojo, rio);

        var recipients = await _store.ListRecipientPublicIdsAsync(_room.Id, _kojo.Id);
        var otherRecipients = await _store.ListRecipientPublicIdsAsync(otherRoom.Id, _kojo.Id);

        Assert.Equal(["gst_kojo", "gst_otto", "gst_rio"], recipients.Order());
        Assert.Equal(["gst_kojo", "gst_nell", "gst_otto", "gst_rio"], otherRecipients.Order());
    }

    private async Task AddBlockAsync(GuestSession blocker, GuestSession blocked)
    {
        await _store.AddBlockAsync(new UserBlock(Now, blocker.Id, blocked.Id));
        await SaveAndClearAsync();
    }

    private async Task AddMuteAsync(Room room, GuestSession mutedBy, GuestSession muted)
    {
        await _store.AddMuteAsync(
            new UserMute(Now, Guid.NewGuid(), room.Id, muted.Id, mutedBy.Id)
        );
        await SaveAndClearAsync();
    }

    // Clearing makes later reads and duplicate checks hit SQLite, not tracked entities.
    private async Task SaveAndClearAsync()
    {
        await _store.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    private GuestSession AddGuest(string name)
    {
        var guest = new GuestSession(Now, Guid.NewGuid(), $"gst_{name}", $"hash-{name}");
        _context.GuestSessions.Add(guest);
        return guest;
    }

    private RoomParticipant AddParticipant(Room room, GuestSession guest)
    {
        var participant = new RoomParticipant(
            Now,
            Guid.NewGuid(),
            room.Id,
            guest.Id,
            RoomRole.Member
        );
        _context.RoomParticipants.Add(participant);
        return participant;
    }

    private Room AddRoom(string publicId)
    {
        var room = Room.CreateMatched(
            Now,
            Guid.NewGuid(),
            publicId,
            ActivityCatalog.TriviaId,
            "Trivia Battle",
            4
        );
        _context.Rooms.Add(room);
        return room;
    }

    private HuddleDbContext CreateContext()
    {
        // Pooled connections keep the file open, which stops Windows from deleting it.
        var options = new DbContextOptionsBuilder<HuddleDbContext>()
            .UseSqlite($"Data Source={_databasePath};Pooling=False")
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;
        return new HuddleDbContext(options);
    }
}

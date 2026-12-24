using Domain.Guests;
using Microsoft.EntityFrameworkCore;
using Persistence;
using Persistence.Guests;

namespace Persistence.Tests.Guests;

public class GuestSessionStoreTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-persistence-{Guid.NewGuid():N}.db"
    );

    private HuddleDbContext _context = null!;
    private GuestSessionStore _store = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<HuddleDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options;

        _context = new HuddleDbContext(options);
        await _context.Database.MigrateAsync();
        _store = new GuestSessionStore(_context);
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
    public async Task Add_and_get_by_token_hash_returns_the_saved_session()
    {
        var session = CreateSession("gst_maple", "hash-maple");

        await _store.AddAsync(session);
        await _store.SaveChangesAsync();

        var loaded = await _store.GetByTokenHashAsync("hash-maple");

        Assert.NotNull(loaded);
        Assert.Equal(session.Id, loaded.Id);
        Assert.Equal("gst_maple", loaded.PublicId);
    }

    [Fact]
    public async Task Get_by_public_id_returns_the_saved_session()
    {
        var session = CreateSession("gst_rio", "hash-rio");

        await _store.AddAsync(session);
        await _store.SaveChangesAsync();

        var loaded = await _store.GetByPublicIdAsync("gst_rio");

        Assert.NotNull(loaded);
        Assert.Equal("hash-rio", loaded.TokenHash);
    }

    [Fact]
    public async Task Get_by_token_hash_returns_null_when_missing()
    {
        var loaded = await _store.GetByTokenHashAsync("missing-hash");

        Assert.Null(loaded);
    }

    [Fact]
    public async Task Save_persists_onboarding_changes()
    {
        var session = CreateSession("gst_nell", "hash-nell");
        await _store.AddAsync(session);
        await _store.SaveChangesAsync();

        var loaded = await _store.GetByPublicIdAsync("gst_nell");
        Assert.NotNull(loaded);
        loaded.AttestAge(Now);
        loaded.Onboard(Now, "Nell", "cat");
        await _store.SaveChangesAsync();

        await using var freshContext = CreateContext();
        var reloaded = await freshContext.GuestSessions.SingleAsync(guest =>
            guest.PublicId == "gst_nell"
        );

        Assert.Equal("Nell", reloaded.Nickname);
        Assert.Equal("cat", reloaded.AvatarId);
    }

    [Fact]
    public async Task Add_rejects_a_duplicate_public_id()
    {
        await _store.AddAsync(CreateSession("gst_maple", "hash-one"));
        await _store.SaveChangesAsync();

        await _store.AddAsync(CreateSession("gst_maple", "hash-two"));

        await Assert.ThrowsAsync<DbUpdateException>(() => _store.SaveChangesAsync());
    }

    [Fact]
    public async Task Add_rejects_a_duplicate_token_hash()
    {
        await _store.AddAsync(CreateSession("gst_one", "shared-hash"));
        await _store.SaveChangesAsync();

        await _store.AddAsync(CreateSession("gst_two", "shared-hash"));

        await Assert.ThrowsAsync<DbUpdateException>(() => _store.SaveChangesAsync());
    }

    private HuddleDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<HuddleDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options;
        return new HuddleDbContext(options);
    }

    private static GuestSession CreateSession(string publicId, string tokenHash) =>
        new(Now, Guid.NewGuid(), publicId, tokenHash);
}

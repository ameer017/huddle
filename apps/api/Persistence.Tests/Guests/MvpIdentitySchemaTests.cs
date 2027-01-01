using Microsoft.EntityFrameworkCore;
using Persistence;

namespace Persistence.Tests.Guests;

public class MvpIdentitySchemaTests : IAsyncLifetime
{
    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-mvp-scope-{Guid.NewGuid():N}.db"
    );

    private HuddleDbContext _context = null!;

    public async Task InitializeAsync()
    {
        var options = new DbContextOptionsBuilder<HuddleDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options;

        _context = new HuddleDbContext(options);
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
    public async Task Migration_keeps_accounts_and_communities_out_of_the_schema()
    {
        var tables = new List<string>();
        await using var command = _context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table'";
        await _context.Database.OpenConnectionAsync();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        Assert.Contains("GuestSessions", tables);
        foreach (
            var later in new[]
            {
                "Users",
                "users",
                "UserProfiles",
                "user_profiles",
                "Communities",
                "communities",
                "CommunityMembers",
                "community_members",
                "Follows",
                "follows",
                "FriendRequests",
                "friend_requests",
                "Friendships",
                "friendships",
            }
        )
        {
            Assert.DoesNotContain(later, tables);
        }
        Assert.Null(_context.Model.FindEntityType("Domain.Users.User"));
        Assert.NotNull(_context.Model.FindEntityType(typeof(Domain.Guests.GuestSession))?.FindProperty("LinkedUserId"));
    }
}

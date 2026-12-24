using Domain.Guests;
using Domain.Matchmaking;
using Domain.Rooms;
using Microsoft.EntityFrameworkCore;
using Persistence;

namespace Persistence.Tests.Matchmaking;

public class MatchmakingSchemaTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 15, 0, 0, TimeSpan.Zero);

    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-matchmaking-{Guid.NewGuid():N}.db"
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
    public async Task Migration_seeds_the_activity_catalogue()
    {
        var activities = await _context.Activities.OrderBy(activity => activity.Slug).ToListAsync();

        Assert.Equal(3, activities.Count);
        Assert.Contains(activities, activity => activity.Slug == "trivia" && activity.MaxPlayers == 8);
        Assert.Contains(
            activities,
            activity => activity.Slug == "would-you-rather" && activity.MaxPlayers == 8
        );
        Assert.Contains(
            activities,
            activity => activity.Slug == "impostor" && activity.MinPlayers == 4
        );
    }

    [Fact]
    public async Task Guest_cannot_hold_two_open_tickets()
    {
        var guest = await AddGuestAsync();
        _context.MatchmakingTickets.Add(CreateQuick(guest.Id));
        await _context.SaveChangesAsync();

        _context.MatchmakingTickets.Add(CreateQuick(guest.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task Guest_can_queue_again_after_the_previous_ticket_is_cancelled()
    {
        var guest = await AddGuestAsync();
        var first = CreateQuick(guest.Id);
        first.Cancel();
        _context.MatchmakingTickets.Add(first);
        await _context.SaveChangesAsync();

        _context.MatchmakingTickets.Add(CreateQuick(guest.Id));
        await _context.SaveChangesAsync();

        var queued = await _context.MatchmakingTickets.CountAsync(ticket =>
            ticket.GuestSessionId == guest.Id && ticket.Status == MatchmakingTicketStatus.Queued
        );
        Assert.Equal(1, queued);
    }

    [Fact]
    public async Task Matched_room_and_preferences_persist_with_the_ticket()
    {
        var guest = await AddGuestAsync();
        var ticket = new MatchmakingTicket(
            Now,
            Guid.NewGuid(),
            guest.Id,
            MatchmakingMode.Custom,
            ActivityCatalog.Trivia,
            4,
            "en"
        );
        var room = Room.CreateMatched(
            Now,
            Guid.NewGuid(),
            "rm_trivia-1",
            ActivityCatalog.TriviaId,
            "Trivia Battle",
            4
        );
        ticket.Match(Now, room.Id);

        _context.Rooms.Add(room);
        _context.MatchmakingTickets.Add(ticket);
        _context.MatchmakingPreferences.Add(new MatchmakingPreference(ticket.Id, "music"));
        await _context.SaveChangesAsync();

        _context.MatchmakingTickets.Add(CreateQuick(guest.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
        _context.ChangeTracker.Clear();

        var savedRoom = await _context.Rooms.SingleAsync(entity => entity.Id == room.Id);
        var savedTicket = await _context.MatchmakingTickets.SingleAsync(entity => entity.Id == ticket.Id);
        var preference = await _context.MatchmakingPreferences.SingleAsync();

        Assert.Equal(RoomType.Matched, savedRoom.Type);
        Assert.Equal(RoomVisibility.Private, savedRoom.Visibility);
        Assert.Equal(4, savedRoom.Capacity);
        Assert.Null(savedRoom.HostGuestSessionId);
        Assert.Equal(MatchmakingTicketStatus.Matched, savedTicket.Status);
        Assert.Equal(room.Id, savedTicket.RoomId);
        Assert.Equal("music", preference.InterestKey);
    }

    private async Task<GuestSession> AddGuestAsync()
    {
        var guest = new GuestSession(
            Now,
            Guid.NewGuid(),
            $"gst_{Guid.NewGuid():N}"[..16],
            Guid.NewGuid().ToString("N")
        );
        guest.AttestAge(Now);
        guest.Onboard(Now, "Maple", "fox");
        _context.GuestSessions.Add(guest);
        await _context.SaveChangesAsync();
        return guest;
    }

    private static MatchmakingTicket CreateQuick(Guid guestSessionId) =>
        new(
            Now,
            Guid.NewGuid(),
            guestSessionId,
            MatchmakingMode.Quick,
            ActivityCatalog.Trivia,
            null,
            null
        );

    private HuddleDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<HuddleDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;
        return new HuddleDbContext(options);
    }
}

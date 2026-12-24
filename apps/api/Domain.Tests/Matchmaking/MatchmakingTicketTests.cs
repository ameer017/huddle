using Domain.Matchmaking;

namespace Domain.Tests.Matchmaking;

public class MatchmakingTicketTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid TicketId = Guid.Parse("66666666-6666-4666-8666-666666666601");
    private static readonly Guid GuestId = Guid.Parse("11111111-1111-4111-8111-111111111101");
    private static readonly Guid RoomId = Guid.Parse("22222222-2222-4222-8222-222222222204");

    [Fact]
    public void Constructor_creates_a_queued_quick_match_ticket()
    {
        var ticket = CreateQuick();

        Assert.Equal(TicketId, ticket.Id);
        Assert.Equal(GuestId, ticket.GuestSessionId);
        Assert.Equal(MatchmakingMode.Quick, ticket.Mode);
        Assert.Equal(ActivityCatalog.TriviaId, ticket.ActivityId);
        Assert.Null(ticket.PreferredGroupSize);
        Assert.Null(ticket.Language);
        Assert.Equal(MatchmakingTicketStatus.Queued, ticket.Status);
        Assert.Null(ticket.RoomId);
        Assert.Equal(Now, ticket.CreatedAt);
        Assert.Equal(Now.Add(MatchmakingLimits.QueueTtl), ticket.ExpiresAt);
        Assert.True(ticket.IsQueued);
        Assert.True(ticket.IsOpen);
        Assert.False(ticket.HasExpired(Now));
    }

    [Fact]
    public void Constructor_creates_a_custom_match_ticket()
    {
        var ticket = CreateCustom();

        Assert.Equal(MatchmakingMode.Custom, ticket.Mode);
        Assert.Equal(4, ticket.PreferredGroupSize);
        Assert.Equal("en", ticket.Language);
    }

    [Fact]
    public void Constructor_uses_the_given_queue_ttl()
    {
        var ticket = new MatchmakingTicket(
            Now,
            TicketId,
            GuestId,
            MatchmakingMode.Quick,
            ActivityCatalog.Trivia,
            null,
            null,
            TimeSpan.FromSeconds(30)
        );

        Assert.Equal(Now.AddSeconds(30), ticket.ExpiresAt);
    }

    [Fact]
    public void Constructor_rejects_a_non_positive_queue_ttl()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new MatchmakingTicket(
                Now,
                TicketId,
                GuestId,
                MatchmakingMode.Quick,
                ActivityCatalog.Trivia,
                null,
                null,
                TimeSpan.Zero
            )
        );

        Assert.Equal("queueTtl", error.ParamName);
    }

    [Fact]
    public void Constructor_rejects_quick_match_with_a_group_size()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new MatchmakingTicket(
                Now,
                TicketId,
                GuestId,
                MatchmakingMode.Quick,
                ActivityCatalog.Trivia,
                4,
                null
            )
        );

        Assert.Equal("preferredGroupSize", error.ParamName);
    }

    [Fact]
    public void Constructor_rejects_custom_match_outside_the_activity_range()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new MatchmakingTicket(
                Now,
                TicketId,
                GuestId,
                MatchmakingMode.Custom,
                ActivityCatalog.Impostor,
                3,
                "en"
            )
        );

        Assert.Equal("preferredGroupSize", error.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("de")]
    public void Constructor_rejects_an_unsupported_custom_language(string language)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new MatchmakingTicket(
                Now,
                TicketId,
                GuestId,
                MatchmakingMode.Custom,
                ActivityCatalog.Trivia,
                4,
                language
            )
        );

        Assert.Equal("language", error.ParamName);
    }

    [Fact]
    public void Constructor_rejects_a_disabled_activity()
    {
        var activity = new Activity(Guid.NewGuid(), "trivia", "Trivia Battle", 2, 8, enabled: false);

        var error = Assert.Throws<InvalidOperationException>(() =>
            new MatchmakingTicket(
                Now,
                TicketId,
                GuestId,
                MatchmakingMode.Quick,
                activity,
                null,
                null
            )
        );

        Assert.Equal("Activity is not available.", error.Message);
    }

    [Fact]
    public void Match_assigns_the_room_and_keeps_the_ticket_open()
    {
        var ticket = CreateQuick();

        ticket.Match(Now.AddSeconds(5), RoomId);

        Assert.Equal(MatchmakingTicketStatus.Matched, ticket.Status);
        Assert.Equal(RoomId, ticket.RoomId);
        Assert.Equal(Now.AddSeconds(5), ticket.MatchedAt);
        Assert.False(ticket.IsQueued);
        Assert.True(ticket.IsOpen);
    }

    [Fact]
    public void Cancel_leaves_the_queue()
    {
        var ticket = CreateQuick();

        ticket.Cancel();

        Assert.Equal(MatchmakingTicketStatus.Cancelled, ticket.Status);
        Assert.False(ticket.IsOpen);
    }

    [Fact]
    public void Expire_marks_a_queued_ticket_expired_after_the_ttl()
    {
        var ticket = CreateQuick();

        ticket.Expire(ticket.ExpiresAt);

        Assert.Equal(MatchmakingTicketStatus.Expired, ticket.Status);
        Assert.False(ticket.IsOpen);
    }

    [Fact]
    public void Expire_rejects_a_ticket_that_is_still_fresh()
    {
        var ticket = CreateQuick();

        var error = Assert.Throws<InvalidOperationException>(() => ticket.Expire(Now));

        Assert.Equal("Ticket has not expired.", error.Message);
    }

    [Fact]
    public void Abandon_expires_a_queued_ticket_without_waiting_for_ttl()
    {
        var ticket = CreateQuick();

        ticket.Abandon();

        Assert.Equal(MatchmakingTicketStatus.Expired, ticket.Status);
        Assert.False(ticket.IsOpen);
    }

    [Fact]
    public void Decline_marks_a_matched_ticket_declined()
    {
        var ticket = CreateQuick();
        ticket.Match(Now, RoomId);

        ticket.Decline();

        Assert.Equal(MatchmakingTicketStatus.Declined, ticket.Status);
        Assert.False(ticket.IsOpen);
    }

    [Fact]
    public void Decline_rejects_a_queued_ticket()
    {
        var ticket = CreateQuick();

        var error = Assert.Throws<InvalidOperationException>(ticket.Decline);

        Assert.Equal("Only a matched ticket can be declined.", error.Message);
    }

    private static MatchmakingTicket CreateQuick() =>
        new(Now, TicketId, GuestId, MatchmakingMode.Quick, ActivityCatalog.Trivia, null, null);

    private static MatchmakingTicket CreateCustom() =>
        new(Now, TicketId, GuestId, MatchmakingMode.Custom, ActivityCatalog.Trivia, 4, "EN");
}

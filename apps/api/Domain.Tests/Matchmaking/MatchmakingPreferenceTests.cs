using Domain.Matchmaking;

namespace Domain.Tests.Matchmaking;

public class MatchmakingPreferenceTests
{
    private static readonly Guid TicketId = Guid.Parse("66666666-6666-4666-8666-666666666602");

    [Fact]
    public void Constructor_stores_a_normalized_interest_key()
    {
        var preference = new MatchmakingPreference(TicketId, "  Music  ");

        Assert.Equal(TicketId, preference.TicketId);
        Assert.Equal("music", preference.InterestKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_rejects_a_blank_interest(string interestKey)
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new MatchmakingPreference(TicketId, interestKey)
        );

        Assert.Equal("interestKey", error.ParamName);
    }

    [Fact]
    public void Constructor_rejects_an_interest_with_spaces()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new MatchmakingPreference(TicketId, "board games")
        );

        Assert.Equal("interestKey", error.ParamName);
    }
}

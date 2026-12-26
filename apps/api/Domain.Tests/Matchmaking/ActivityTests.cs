using Domain.Matchmaking;

namespace Domain.Tests.Matchmaking;

public class ActivityTests
{
    [Fact]
    public void Catalog_seeds_the_three_launch_activities()
    {
        Assert.Equal(3, ActivityCatalog.All.Count);
        Assert.Equal("trivia", ActivityCatalog.Trivia.Slug);
        Assert.Equal(2, ActivityCatalog.Trivia.MinPlayers);
        Assert.Equal(8, ActivityCatalog.Trivia.MaxPlayers);
        Assert.Equal("would-you-rather", ActivityCatalog.WouldYouRather.Slug);
        Assert.Equal(2, ActivityCatalog.WouldYouRather.MinPlayers);
        Assert.Equal(8, ActivityCatalog.WouldYouRather.MaxPlayers);
        Assert.Equal("impostor", ActivityCatalog.Impostor.Slug);
        Assert.Equal(2, ActivityCatalog.Impostor.MinPlayers);
        Assert.Equal(8, ActivityCatalog.Impostor.MaxPlayers);
        Assert.All(ActivityCatalog.All, activity => Assert.True(activity.Enabled));
    }

    [Fact]
    public void FindBySlug_returns_the_matching_activity()
    {
        var activity = ActivityCatalog.FindBySlug("  Would-You-Rather  ");

        Assert.NotNull(activity);
        Assert.Equal(ActivityCatalog.WouldYouRatherId, activity.Id);
    }

    [Fact]
    public void AllowsGroupSize_accepts_sizes_inside_the_activity_range()
    {
        Assert.True(ActivityCatalog.Impostor.AllowsGroupSize(2));
        Assert.True(ActivityCatalog.Impostor.AllowsGroupSize(8));
        Assert.False(ActivityCatalog.Impostor.AllowsGroupSize(1));
        Assert.False(ActivityCatalog.Impostor.AllowsGroupSize(9));
    }

    [Fact]
    public void Constructor_rejects_a_minimum_above_the_maximum()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            new Activity(Guid.NewGuid(), "trivia", "Trivia Battle", 8, 2, enabled: true)
        );

        Assert.Equal("minPlayers", error.ParamName);
    }

    [Fact]
    public void EnsureEnabled_rejects_a_disabled_activity()
    {
        var activity = new Activity(Guid.NewGuid(), "trivia", "Trivia Battle", 2, 8, enabled: false);

        var error = Assert.Throws<InvalidOperationException>(activity.EnsureEnabled);

        Assert.Equal("Activity is not available.", error.Message);
    }
}

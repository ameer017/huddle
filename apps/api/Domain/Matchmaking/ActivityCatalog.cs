namespace Domain.Matchmaking;

public static class ActivityCatalog
{
    public static readonly Guid TriviaId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
    public static readonly Guid WouldYouRatherId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2");
    public static readonly Guid ImpostorId = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa3");

    public static readonly Activity Trivia = new(
        TriviaId,
        "trivia",
        "Trivia Battle",
        2,
        8,
        enabled: true
    );

    public static readonly Activity WouldYouRather = new(
        WouldYouRatherId,
        "would-you-rather",
        "Would You Rather",
        2,
        8,
        enabled: true
    );

    public static readonly Activity Impostor = new(
        ImpostorId,
        "impostor",
        "Find the Impostor",
        2,
        8,
        enabled: true
    );

    public static IReadOnlyList<Activity> All { get; } = [Trivia, WouldYouRather, Impostor];

    public static Activity? FindBySlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return null;
        }

        var normalized = slug.Trim().ToLowerInvariant();
        return All.FirstOrDefault(activity => activity.Slug == normalized);
    }
}

namespace Domain.Guests;

public static class GuestAvatars
{
    public static readonly IReadOnlySet<string> AllowedIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "bear",
        "bunny",
        "cat",
        "fox",
        "owl",
        "sprout",
        "bot",
        "ghost",
        "star",
        "moon",
        "cloud",
        "drop",
        "mask-01",
        "mask-02",
        "mask-03",
        "mask-04",
        "mask-05",
        "mask-06",
        "mask-07",
        "mask-08",
        "mask-09",
        "mask-10",
        "mask-11",
        "mask-12",
        "face-01",
        "face-02",
        "face-03",
        "face-04",
        "face-05",
        "face-06",
        "face-07",
        "face-08",
        "face-09",
        "face-10",
        "face-11",
        "face-12",
    };

    public static bool IsAllowed(string avatarId) => AllowedIds.Contains(avatarId);
}

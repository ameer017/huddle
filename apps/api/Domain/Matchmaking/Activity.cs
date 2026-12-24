using Domain.Rooms;

namespace Domain.Matchmaking;

public class Activity
{
    public Guid Id { get; private set; }
    public string Slug { get; private set; }
    public string Name { get; private set; }
    public int MinPlayers { get; private set; }
    public int MaxPlayers { get; private set; }
    public bool Enabled { get; private set; }

    public Activity(Guid id, string slug, string name, int minPlayers, int maxPlayers, bool enabled)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        Id = id;
        Slug = NormalizeSlug(slug);
        Name = NormalizeName(name);
        SetPlayerRange(minPlayers, maxPlayers);
        Enabled = enabled;
    }

    private Activity()
    {
        Slug = null!;
        Name = null!;
    }

    public bool AllowsGroupSize(int groupSize) =>
        groupSize >= MinPlayers && groupSize <= MaxPlayers;

    public void EnsureEnabled()
    {
        if (!Enabled)
        {
            throw new InvalidOperationException("Activity is not available.");
        }
    }

    public static string NormalizeSlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new ArgumentException("Slug is required.", nameof(slug));
        }

        return slug.Trim().ToLowerInvariant();
    }

    public static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Name is required.", nameof(name));
        }

        var trimmed = name.Trim();
        if (trimmed.Length > RoomLimits.MaxTitleLength)
        {
            throw new ArgumentException("Name must be 1 to 60 characters.", nameof(name));
        }

        return trimmed;
    }

    private void SetPlayerRange(int minPlayers, int maxPlayers)
    {
        if (minPlayers < RoomLimits.MinCapacity || maxPlayers > RoomLimits.MaxCapacity)
        {
            throw new ArgumentException("Player range must be 2 to 16.", nameof(minPlayers));
        }

        if (minPlayers > maxPlayers)
        {
            throw new ArgumentException("Minimum players cannot exceed maximum players.", nameof(minPlayers));
        }

        MinPlayers = minPlayers;
        MaxPlayers = maxPlayers;
    }
}

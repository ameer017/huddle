namespace Domain.Rooms;

public class Room
{
    public Guid Id { get; private set; }
    public string PublicId { get; private set; }
    public RoomType Type { get; private set; }
    public Guid? ActivityId { get; private set; }
    public Guid? HostGuestSessionId { get; private set; }
    public string Title { get; private set; }
    public int Capacity { get; private set; }
    public RoomStatus Status { get; private set; }
    public RoomVisibility Visibility { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public int Version { get; private set; }

    public Room(
        DateTimeOffset now,
        Guid id,
        string publicId,
        RoomType type,
        string title,
        int capacity,
        Guid hostGuestSessionId
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(publicId))
        {
            throw new ArgumentException("Public Id is required.", nameof(publicId));
        }

        if (type != RoomType.Public && type != RoomType.Private)
        {
            throw new ArgumentException("Room type must be public or private.", nameof(type));
        }

        if (hostGuestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Host is required.", nameof(hostGuestSessionId));
        }

        Id = id;
        PublicId = publicId.Trim();
        Type = type;
        ActivityId = null;
        HostGuestSessionId = hostGuestSessionId;
        Title = NormalizeTitle(title);
        Capacity = NormalizeCapacity(capacity);
        Status = RoomStatus.Active;
        Visibility = type == RoomType.Public ? RoomVisibility.Public : RoomVisibility.Private;
        CreatedAt = now;
        ExpiresAt = now.Add(RoomLimits.Lifetime);
        ClosedAt = null;
        Version = 1;
    }

    public static Room CreateMatched(
        DateTimeOffset now,
        Guid id,
        string publicId,
        Guid activityId,
        string title,
        int capacity
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(publicId))
        {
            throw new ArgumentException("Public Id is required.", nameof(publicId));
        }

        if (activityId == Guid.Empty)
        {
            throw new ArgumentException("Activity is required.", nameof(activityId));
        }

        return new Room
        {
            Id = id,
            PublicId = publicId.Trim(),
            Type = RoomType.Matched,
            ActivityId = activityId,
            HostGuestSessionId = null,
            Title = NormalizeTitle(title),
            Capacity = NormalizeCapacity(capacity),
            Status = RoomStatus.Active,
            Visibility = RoomVisibility.Private,
            CreatedAt = now,
            ExpiresAt = now.Add(RoomLimits.Lifetime),
            ClosedAt = null,
            Version = 1,
        };
    }

    private Room()
    {
        PublicId = null!;
        Title = null!;
    }

    public bool IsPrivate => Type == RoomType.Private || Visibility == RoomVisibility.Private;

    public bool IsMatched => Type == RoomType.Matched;

    public bool IsActive(DateTimeOffset now)
    {
        RefreshStatus(now);
        return Status == RoomStatus.Active;
    }

    public void RefreshStatus(DateTimeOffset now)
    {
        if (Status == RoomStatus.Active && now >= ExpiresAt)
        {
            Status = RoomStatus.Expired;
        }
    }

    public void EnsureJoinable(DateTimeOffset now, int activeMemberCount)
    {
        RefreshStatus(now);

        if (Status != RoomStatus.Active)
        {
            throw new InvalidOperationException("Room is not available.");
        }

        if (activeMemberCount >= Capacity)
        {
            throw new InvalidOperationException("Room is full.");
        }
    }

    public void Close(DateTimeOffset now)
    {
        RefreshStatus(now);

        if (Type != RoomType.Private && Type != RoomType.Matched)
        {
            throw new InvalidOperationException("Only private or matched rooms can be closed.");
        }

        if (Status == RoomStatus.Closed)
        {
            return;
        }

        if (Status != RoomStatus.Active)
        {
            throw new InvalidOperationException("Room is not available.");
        }

        Status = RoomStatus.Closed;
        ClosedAt = now;
        Touch();
    }

    public void AssignActivity(Guid activityId)
    {
        if (activityId == Guid.Empty)
        {
            throw new ArgumentException("Activity is required.", nameof(activityId));
        }

        if (ActivityId is Guid current && current != activityId)
        {
            throw new InvalidOperationException("Room already has an activity.");
        }

        ActivityId = activityId;
        Touch();
    }

    public void AssignHost(Guid guestSessionId)
    {
        if (guestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Host is required.", nameof(guestSessionId));
        }

        HostGuestSessionId = guestSessionId;
        Touch();
    }

    public void ClearHost()
    {
        HostGuestSessionId = null;
        Touch();
    }

    public void Touch()
    {
        Version++;
    }

    public static string NormalizeTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Title is required.", nameof(title));
        }

        var trimmed = title.Trim();
        if (
            trimmed.Length < RoomLimits.MinTitleLength
            || trimmed.Length > RoomLimits.MaxTitleLength
        )
        {
            throw new ArgumentException("Title must be 1 to 60 characters.", nameof(title));
        }

        return trimmed;
    }

    public static int NormalizeCapacity(int capacity)
    {
        if (capacity < RoomLimits.MinCapacity || capacity > RoomLimits.MaxCapacity)
        {
            throw new ArgumentException("Capacity must be 2 to 16.", nameof(capacity));
        }

        return capacity;
    }
}

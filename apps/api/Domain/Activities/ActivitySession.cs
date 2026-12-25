namespace Domain.Activities;

public class ActivitySession
{
    public Guid Id { get; private set; }
    public Guid RoomId { get; private set; }
    public Guid ActivityId { get; private set; }
    public ActivitySessionStatus Status { get; private set; }
    public int CurrentRound { get; private set; }
    public int Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string SecretState { get; private set; }
    public string PublicState { get; private set; }

    public ActivitySession(
        DateTimeOffset now,
        Guid id,
        Guid roomId,
        Guid activityId
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (roomId == Guid.Empty)
        {
            throw new ArgumentException("Room is required.", nameof(roomId));
        }

        if (activityId == Guid.Empty)
        {
            throw new ArgumentException("Activity is required.", nameof(activityId));
        }

        Id = id;
        RoomId = roomId;
        ActivityId = activityId;
        Status = ActivitySessionStatus.Pending;
        CurrentRound = 0;
        Version = 1;
        CreatedAt = now;
        StartedAt = null;
        CompletedAt = null;
        SecretState = "{}";
        PublicState = "{}";
    }

    private ActivitySession()
    {
        SecretState = null!;
        PublicState = null!;
    }

    public bool IsOpen =>
        Status
            is ActivitySessionStatus.Pending
                or ActivitySessionStatus.InProgress
                or ActivitySessionStatus.Revealing;

    public bool IsLive =>
        Status is ActivitySessionStatus.InProgress or ActivitySessionStatus.Revealing;

    public void Start(DateTimeOffset now, string secretState, string publicState)
    {
        if (Status != ActivitySessionStatus.Pending)
        {
            throw new InvalidOperationException("Activity has already started.");
        }

        Status = ActivitySessionStatus.InProgress;
        CurrentRound = 1;
        StartedAt = now;
        SecretState = RequireState(secretState);
        PublicState = RequireState(publicState);
        Touch();
    }

    public void SetRound(int round, ActivitySessionStatus status, string publicState)
    {
        if (!IsLive)
        {
            throw new InvalidOperationException("Activity is not in progress.");
        }

        if (round < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(round));
        }

        CurrentRound = round;
        Status = status;
        PublicState = RequireState(publicState);
        Touch();
    }

    public void Complete(DateTimeOffset now, string publicState)
    {
        if (!IsOpen)
        {
            return;
        }

        Status = ActivitySessionStatus.Completed;
        CompletedAt = now;
        PublicState = RequireState(publicState);
        Touch();
    }

    public void Abandon(DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return;
        }

        Status = ActivitySessionStatus.Abandoned;
        CompletedAt = now;
        Touch();
    }

    public void Touch()
    {
        Version++;
    }

    private static string RequireState(string state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            throw new ArgumentException("Activity state is required.", nameof(state));
        }

        return state;
    }
}

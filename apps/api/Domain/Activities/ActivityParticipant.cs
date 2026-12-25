namespace Domain.Activities;

public class ActivityParticipant
{
    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public Guid GuestSessionId { get; private set; }
    public int Score { get; private set; }
    public string? Role { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
    public DateTimeOffset? LeftAt { get; private set; }

    public ActivityParticipant(
        DateTimeOffset now,
        Guid id,
        Guid sessionId,
        Guid guestSessionId
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (sessionId == Guid.Empty)
        {
            throw new ArgumentException("Session is required.", nameof(sessionId));
        }

        if (guestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Guest is required.", nameof(guestSessionId));
        }

        Id = id;
        SessionId = sessionId;
        GuestSessionId = guestSessionId;
        Score = 0;
        Role = null;
        JoinedAt = now;
        LeftAt = null;
    }

    private ActivityParticipant()
    {
    }

    public bool IsActive => LeftAt is null;

    public void AssignRole(string role)
    {
        if (string.IsNullOrWhiteSpace(role))
        {
            throw new ArgumentException("Role is required.", nameof(role));
        }

        Role = role.Trim();
    }

    public void AddScore(int points)
    {
        if (points < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(points));
        }

        Score += points;
    }

    public void Leave(DateTimeOffset now)
    {
        if (LeftAt is not null)
        {
            return;
        }

        LeftAt = now;
    }
}

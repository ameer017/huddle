namespace Domain.Activities;

public class ActivityRound
{
    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public int RoundNumber { get; private set; }
    public string Phase { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public DateTimeOffset? RevealAt { get; private set; }
    public string SecretState { get; private set; }
    public string PublicState { get; private set; }

    public ActivityRound(
        DateTimeOffset now,
        Guid id,
        Guid sessionId,
        int roundNumber,
        string phase,
        DateTimeOffset endsAt,
        string secretState,
        string publicState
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

        if (roundNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(roundNumber));
        }

        Id = id;
        SessionId = sessionId;
        RoundNumber = roundNumber;
        Phase = RequirePhase(phase);
        StartedAt = now;
        EndsAt = endsAt;
        RevealAt = null;
        SecretState = RequireState(secretState);
        PublicState = RequireState(publicState);
    }

    private ActivityRound()
    {
        Phase = null!;
        SecretState = null!;
        PublicState = null!;
    }

    public bool HasExpired(DateTimeOffset now) => now >= EndsAt;

    public void MoveTo(string phase, DateTimeOffset now, DateTimeOffset endsAt, string publicState)
    {
        Phase = RequirePhase(phase);
        StartedAt = now;
        EndsAt = endsAt;
        PublicState = RequireState(publicState);
        if (phase == ActivityPhases.Revealing)
        {
            RevealAt = now;
        }
    }

    public void SetPublicState(string publicState)
    {
        PublicState = RequireState(publicState);
    }

    private static string RequirePhase(string phase)
    {
        if (string.IsNullOrWhiteSpace(phase))
        {
            throw new ArgumentException("Phase is required.", nameof(phase));
        }

        return phase.Trim();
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

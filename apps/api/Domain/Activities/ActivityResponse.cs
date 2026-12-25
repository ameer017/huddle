namespace Domain.Activities;

public class ActivityResponse
{
    public Guid Id { get; private set; }
    public Guid SessionId { get; private set; }
    public Guid RoundId { get; private set; }
    public Guid GuestSessionId { get; private set; }
    public string ResponseType { get; private set; }
    public string Payload { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public ActivityResponse(
        DateTimeOffset now,
        Guid id,
        Guid sessionId,
        Guid roundId,
        Guid guestSessionId,
        string responseType,
        string payload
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

        if (roundId == Guid.Empty)
        {
            throw new ArgumentException("Round is required.", nameof(roundId));
        }

        if (guestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Guest is required.", nameof(guestSessionId));
        }

        if (string.IsNullOrWhiteSpace(responseType))
        {
            throw new ArgumentException("Response type is required.", nameof(responseType));
        }

        if (string.IsNullOrWhiteSpace(payload))
        {
            throw new ArgumentException("Payload is required.", nameof(payload));
        }

        Id = id;
        SessionId = sessionId;
        RoundId = roundId;
        GuestSessionId = guestSessionId;
        ResponseType = responseType.Trim();
        Payload = payload;
        CreatedAt = now;
    }

    private ActivityResponse()
    {
        ResponseType = null!;
        Payload = null!;
    }
}

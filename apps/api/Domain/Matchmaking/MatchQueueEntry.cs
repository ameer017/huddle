namespace Domain.Matchmaking;

public sealed record MatchQueueEntry(
    Guid TicketId,
    Guid GuestSessionId,
    string QueueKey,
    DateTimeOffset EnqueuedAt,
    DateTimeOffset ExpiresAt
);

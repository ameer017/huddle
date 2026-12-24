namespace Domain.Matchmaking;

public class MatchmakingTicket
{
    public Guid Id { get; private set; }
    public Guid GuestSessionId { get; private set; }
    public MatchmakingMode Mode { get; private set; }
    public Guid ActivityId { get; private set; }
    public int? PreferredGroupSize { get; private set; }
    public string? Language { get; private set; }
    public MatchmakingTicketStatus Status { get; private set; }
    public Guid? RoomId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? MatchedAt { get; private set; }

    public MatchmakingTicket(
        DateTimeOffset now,
        Guid id,
        Guid guestSessionId,
        MatchmakingMode mode,
        Activity activity,
        int? preferredGroupSize,
        string? language,
        TimeSpan? queueTtl = null
    )
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Id is empty.", nameof(id));
        }

        if (guestSessionId == Guid.Empty)
        {
            throw new ArgumentException("Guest is required.", nameof(guestSessionId));
        }

        ArgumentNullException.ThrowIfNull(activity);
        activity.EnsureEnabled();
        if (queueTtl is { } ttl && ttl <= TimeSpan.Zero)
        {
            throw new ArgumentException("Queue TTL must be positive.", nameof(queueTtl));
        }

        Id = id;
        GuestSessionId = guestSessionId;
        Mode = mode;
        ActivityId = activity.Id;
        PreferredGroupSize = NormalizeGroupSize(mode, activity, preferredGroupSize);
        Language = NormalizeLanguage(mode, language);
        Status = MatchmakingTicketStatus.Queued;
        RoomId = null;
        CreatedAt = now;
        ExpiresAt = now.Add(queueTtl ?? MatchmakingLimits.QueueTtl);
        MatchedAt = null;
    }

    private MatchmakingTicket()
    {
    }

    public bool IsQueued => Status == MatchmakingTicketStatus.Queued;

    public bool IsOpen =>
        Status is MatchmakingTicketStatus.Queued or MatchmakingTicketStatus.Matched;

    public bool HasExpired(DateTimeOffset now) => IsQueued && now >= ExpiresAt;

    public void Cancel()
    {
        if (Status == MatchmakingTicketStatus.Cancelled)
        {
            return;
        }

        EnsureQueued("Only a queued ticket can leave the queue.");
        Status = MatchmakingTicketStatus.Cancelled;
    }

    public void Expire(DateTimeOffset now)
    {
        if (Status == MatchmakingTicketStatus.Expired)
        {
            return;
        }

        EnsureQueued("Only a queued ticket can expire.");
        if (now < ExpiresAt)
        {
            throw new InvalidOperationException("Ticket has not expired.");
        }

        Status = MatchmakingTicketStatus.Expired;
    }

    public void Abandon()
    {
        if (Status == MatchmakingTicketStatus.Expired)
        {
            return;
        }

        EnsureQueued("Only a queued ticket can expire.");
        Status = MatchmakingTicketStatus.Expired;
    }

    public void Match(DateTimeOffset now, Guid roomId)
    {
        if (roomId == Guid.Empty)
        {
            throw new ArgumentException("Room is required.", nameof(roomId));
        }

        EnsureQueued("Only a queued ticket can be matched.");
        if (HasExpired(now))
        {
            throw new InvalidOperationException("Ticket has expired.");
        }

        Status = MatchmakingTicketStatus.Matched;
        RoomId = roomId;
        MatchedAt = now;
    }

    public void Decline()
    {
        if (Status == MatchmakingTicketStatus.Declined)
        {
            return;
        }

        if (Status != MatchmakingTicketStatus.Matched)
        {
            throw new InvalidOperationException("Only a matched ticket can be declined.");
        }

        Status = MatchmakingTicketStatus.Declined;
    }

    public static string? NormalizeLanguage(MatchmakingMode mode, string? language)
    {
        if (mode == MatchmakingMode.Quick)
        {
            if (!string.IsNullOrWhiteSpace(language))
            {
                throw new ArgumentException("Quick Match does not take a language.", nameof(language));
            }

            return null;
        }

        if (string.IsNullOrWhiteSpace(language))
        {
            throw new ArgumentException("Language is required.", nameof(language));
        }

        var normalized = language.Trim().ToLowerInvariant();
        if (!MatchmakingLimits.IsSupportedLanguage(normalized))
        {
            throw new ArgumentException("Language is not supported.", nameof(language));
        }

        return normalized;
    }

    private static int? NormalizeGroupSize(
        MatchmakingMode mode,
        Activity activity,
        int? preferredGroupSize
    )
    {
        if (mode == MatchmakingMode.Quick)
        {
            if (preferredGroupSize is not null)
            {
                throw new ArgumentException(
                    "Quick Match does not take a group size.",
                    nameof(preferredGroupSize)
                );
            }

            return null;
        }

        if (preferredGroupSize is null)
        {
            throw new ArgumentException("Group size is required.", nameof(preferredGroupSize));
        }

        if (!activity.AllowsGroupSize(preferredGroupSize.Value))
        {
            throw new ArgumentException(
                "Group size is outside the activity range.",
                nameof(preferredGroupSize)
            );
        }

        return preferredGroupSize;
    }

    private void EnsureQueued(string message)
    {
        if (Status != MatchmakingTicketStatus.Queued)
        {
            throw new InvalidOperationException(message);
        }
    }
}

namespace Domain.Matchmaking;

public class MatchmakingPreference
{
    public Guid TicketId { get; private set; }
    public string InterestKey { get; private set; }

    public MatchmakingPreference(Guid ticketId, string interestKey)
    {
        if (ticketId == Guid.Empty)
        {
            throw new ArgumentException("Ticket is required.", nameof(ticketId));
        }

        TicketId = ticketId;
        InterestKey = NormalizeInterestKey(interestKey);
    }

    private MatchmakingPreference()
    {
        InterestKey = null!;
    }

    public static string NormalizeInterestKey(string interestKey)
    {
        if (string.IsNullOrWhiteSpace(interestKey))
        {
            throw new ArgumentException("Interest is required.", nameof(interestKey));
        }

        var normalized = interestKey.Trim().ToLowerInvariant();
        if (
            normalized.Length < MatchmakingLimits.MinInterestKeyLength
            || normalized.Length > MatchmakingLimits.MaxInterestKeyLength
        )
        {
            throw new ArgumentException("Interest must be 1 to 32 characters.", nameof(interestKey));
        }

        foreach (var character in normalized)
        {
            if (char.IsAsciiLetterOrDigit(character) || character is '-' or '_')
            {
                continue;
            }

            throw new ArgumentException(
                "Interest may contain letters, numbers, hyphens, and underscores.",
                nameof(interestKey)
            );
        }

        return normalized;
    }
}

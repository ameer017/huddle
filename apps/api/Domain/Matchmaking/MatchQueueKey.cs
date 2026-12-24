namespace Domain.Matchmaking;

public static class MatchQueueKey
{
    public static string For(MatchmakingTicket ticket, string activitySlug)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var slug = Activity.NormalizeSlug(activitySlug);
        if (ticket.Mode == MatchmakingMode.Quick)
        {
            return $"quick:{slug}";
        }

        return $"custom:{slug}:{ticket.PreferredGroupSize}:{ticket.Language}";
    }
}

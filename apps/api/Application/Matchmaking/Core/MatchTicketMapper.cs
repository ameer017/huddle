using Domain.Matchmaking;
using Domain.Rooms;

namespace Application.Matchmaking.Core;

public static class MatchTicketMapper
{
    public static MatchTicketView ToView(
        MatchmakingTicket ticket,
        Activity activity,
        IReadOnlyList<MatchmakingPreference> preferences,
        Room? room,
        IReadOnlyList<MatchWaitingGuestView> waiting
    ) =>
        new(
            ToApiValue(ticket.Status),
            ToApiValue(ticket.Mode),
            activity.Slug,
            ticket.PreferredGroupSize,
            ticket.Language,
            preferences.Select(preference => preference.InterestKey).OrderBy(key => key).ToList(),
            ticket.ExpiresAt,
            ticket.MatchedAt,
            room?.PublicId,
            waiting
        );

    public static string ToApiValue(MatchmakingTicketStatus status) =>
        status switch
        {
            MatchmakingTicketStatus.Queued => "queued",
            MatchmakingTicketStatus.Matched => "matched",
            MatchmakingTicketStatus.Cancelled => "cancelled",
            MatchmakingTicketStatus.Expired => "expired",
            MatchmakingTicketStatus.Declined => "declined",
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown ticket status."),
        };

    public static string ToApiValue(MatchmakingMode mode) =>
        mode switch
        {
            MatchmakingMode.Quick => "quick",
            MatchmakingMode.Custom => "custom",
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown match mode."),
        };
}

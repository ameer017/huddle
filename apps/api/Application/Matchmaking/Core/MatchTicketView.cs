namespace Application.Matchmaking.Core;

public sealed record MatchTicketView(
    string Status,
    string Mode,
    string Activity,
    int? PreferredGroupSize,
    string? Language,
    IReadOnlyList<string> Interests,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? MatchedAt,
    string? RoomPublicId,
    IReadOnlyList<MatchWaitingGuestView> Waiting
);

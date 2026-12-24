namespace Application.Matchmaking.Core;

public sealed record CustomMatchRequest(
    string? Activity,
    int? GroupSize,
    string? Language,
    IReadOnlyList<string>? Interests
);

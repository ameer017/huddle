namespace Application.Matchmaking.Core;

public sealed record QuickMatchRequest(string? Activity, IReadOnlyList<string>? Interests);

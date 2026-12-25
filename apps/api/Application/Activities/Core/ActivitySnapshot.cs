namespace Application.Activities.Core;

public sealed record ActivitySnapshot(
    string RoomPublicId,
    string Activity,
    string Status,
    int CurrentRound,
    string Phase,
    DateTimeOffset? EndsAt,
    IReadOnlyList<ActivityPlayerView> Players,
    object PublicState,
    object? PrivateState
);

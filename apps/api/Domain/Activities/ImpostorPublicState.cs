namespace Domain.Activities;

public sealed record ImpostorPublicState(
    string Category,
    int SubmittedCount,
    int PlayerCount,
    IReadOnlyList<ImpostorClueView>? Clues,
    IReadOnlyList<ImpostorVoteView>? Votes,
    string? ImpostorPublicId,
    string? Word,
    string? Outcome
);

public sealed record ImpostorClueView(string PublicId, string Clue);

public sealed record ImpostorVoteView(string PublicId, string TargetPublicId);

public sealed record ImpostorPrivateState(string? Role, string? Word, string? Clue, string? VotePublicId);

public sealed record ImpostorCluePayload(string Clue);

public sealed record ImpostorVotePayload(Guid TargetGuestSessionId);

namespace Domain.Activities;

public sealed record WouldYouRatherPublicState(
    string Prompt,
    string OptionA,
    string OptionB,
    int SubmittedCount,
    int PlayerCount,
    int? VotesA,
    int? VotesB,
    IReadOnlyList<WouldYouRatherVoteView>? Votes
);

public sealed record WouldYouRatherVoteView(string PublicId, string Vote);

public sealed record WouldYouRatherPrivateState(string? Vote);

namespace Domain.Activities;

public sealed record TriviaPublicState(
    string Prompt,
    IReadOnlyList<string> Options,
    int SubmittedCount,
    int PlayerCount,
    int? CorrectIndex,
    IReadOnlyList<TriviaAnswerView>? Answers,
    IReadOnlyList<TriviaScoreView> Leaderboard
);

public sealed record TriviaAnswerView(string PublicId, int OptionIndex, bool Correct, int Awarded);

public sealed record TriviaScoreView(string PublicId, int Score);

public sealed record TriviaPrivateState(int? OptionIndex);

public sealed record TriviaAnswerPayload(int OptionIndex);

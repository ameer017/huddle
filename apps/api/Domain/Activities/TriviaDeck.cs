namespace Domain.Activities;

public sealed record TriviaDeck(IReadOnlyList<TriviaQuestion> Questions);

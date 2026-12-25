namespace Domain.Activities;

public sealed record TriviaQuestion(string Prompt, IReadOnlyList<string> Options, int CorrectIndex);

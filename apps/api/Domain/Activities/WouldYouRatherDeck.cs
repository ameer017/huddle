namespace Domain.Activities;

public sealed record WouldYouRatherDeck(IReadOnlyList<WouldYouRatherPrompt> Prompts);

namespace Domain.Activities;

public sealed record ActivityAction(
    string? Vote,
    int? OptionIndex,
    string? Clue,
    string? TargetPublicId
);

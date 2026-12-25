namespace Application.Activities.Core;

public sealed record SubmitActivityRequest(
    string? Vote,
    int? OptionIndex,
    string? Clue,
    string? TargetPublicId,
    string? GuestPublicId,
    int? Score,
    string? Role
);

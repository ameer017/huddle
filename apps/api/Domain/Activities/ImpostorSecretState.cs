namespace Domain.Activities;

public sealed record ImpostorSecretState(
    string Category,
    string Word,
    Guid ImpostorGuestSessionId
);

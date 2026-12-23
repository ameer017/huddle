namespace Application.Guests.Core;

public sealed record GuestProfile(
    string PublicId,
    string? Nickname,
    string? AvatarId,
    bool AgeAttested,
    bool HasCompletedOnboarding
);

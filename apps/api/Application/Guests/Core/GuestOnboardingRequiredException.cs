namespace Application.Guests.Core;

public sealed class GuestOnboardingRequiredException : InvalidOperationException
{
    public GuestOnboardingRequiredException()
        : base("Onboarding is required.")
    {
    }
}

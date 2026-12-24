namespace Application.Guests.Core;

public sealed class GuestAgeNotAttestedException : InvalidOperationException
{
    public GuestAgeNotAttestedException()
        : base("Age attestation is required.")
    {
    }
}

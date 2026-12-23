namespace Application.Guests.Core;

public sealed class GuestSessionInactiveException : InvalidOperationException
{
    public GuestSessionInactiveException()
        : base("Guest session is not active.")
    {
    }
}

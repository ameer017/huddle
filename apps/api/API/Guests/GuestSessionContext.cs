using Application.Guests.Core;

namespace API.Guests;

public static class GuestSessionContext
{
    private const string TokenKey = "Huddle.GuestToken";
    private const string ProfileKey = "Huddle.GuestProfile";

    public static void SetToken(HttpContext context, string? rawToken)
    {
        context.Items[TokenKey] = rawToken;
    }

    public static string? GetToken(HttpContext context)
    {
        return context.Items.TryGetValue(TokenKey, out var value) ? value as string : null;
    }

    public static void SetProfile(HttpContext context, GuestProfile profile)
    {
        context.Items[ProfileKey] = profile;
    }

    public static GuestProfile? GetProfile(HttpContext context)
    {
        return context.Items.TryGetValue(ProfileKey, out var value) ? value as GuestProfile : null;
    }
}

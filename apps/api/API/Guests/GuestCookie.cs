namespace API.Guests;

internal static class GuestCookie
{
    public static CookieOptions Create(HttpRequest request, TimeSpan? maxAge = null) =>
        new()
        {
            HttpOnly = true,
            Secure = true,
            // An HTTP page calling an HTTPS API is cross-site, so Lax cookies would not be sent.
            SameSite = request.IsHttps ? SameSiteMode.None : SameSiteMode.Lax,
            Path = "/",
            IsEssential = true,
            MaxAge = maxAge,
        };
}

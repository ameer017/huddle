namespace API.Guests;

internal static class GuestCookie
{
    public static CookieOptions Create(HttpRequest request, TimeSpan? maxAge = null)
    {
        var crossSite = request.IsHttps;
        var cookie = new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            // An HTTP page calling an HTTPS API is cross-site, so Lax cookies would not be sent.
            SameSite = crossSite ? SameSiteMode.None : SameSiteMode.Lax,
            Path = "/",
            IsEssential = true,
            MaxAge = maxAge,
        };
        // CHIPS: partitioned third-party cookies survive reloads in browsers that block unpartitioned ones.
        if (crossSite)
        {
            cookie.Extensions.Add("Partitioned");
        }

        return cookie;
    }
}

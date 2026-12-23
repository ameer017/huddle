namespace API.Guests;

public static class GuestSessionCookie
{
    public const string Name = "huddle-guest";

    public static string? Read(HttpRequest request)
    {
        return request.Cookies.TryGetValue(Name, out var token) ? token : null;
    }

    public static void Write(HttpContext context, string rawToken)
    {
        context.Response.Cookies.Append(Name, rawToken, CreateOptions(TimeSpan.FromDays(30)));
    }

    public static void Clear(HttpContext context)
    {
        context.Response.Cookies.Delete(Name, CreateOptions());
    }

    private static CookieOptions CreateOptions(TimeSpan? maxAge = null) =>
        new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            IsEssential = true,
            MaxAge = maxAge,
        };
}

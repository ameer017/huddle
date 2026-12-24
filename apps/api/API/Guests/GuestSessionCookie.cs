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
        context.Response.Cookies.Append(
            Name,
            rawToken,
            GuestCookie.Create(context.Request, TimeSpan.FromDays(30))
        );
    }

    public static void Clear(HttpContext context)
    {
        context.Response.Cookies.Delete(Name, GuestCookie.Create(context.Request));
    }
}

using System.Security.Cryptography;
using System.Text;

namespace API.Guests;

public static class GuestCsrf
{
    public const string CookieName = "huddle-csrf";
    public const string HeaderName = "X-CSRF-Token";

    public static string Issue(HttpContext context)
    {
        if (
            context.Request.Cookies.TryGetValue(CookieName, out var existing)
            && !string.IsNullOrWhiteSpace(existing)
        )
        {
            return existing;
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        context.Response.Cookies.Append(
            CookieName,
            token,
            new CookieOptions
            {
                HttpOnly = false,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                IsEssential = true,
                MaxAge = TimeSpan.FromDays(30),
            }
        );
        return token;
    }

    public static bool IsValid(HttpRequest request)
    {
        if (
            !request.Cookies.TryGetValue(CookieName, out var cookieToken)
            || string.IsNullOrWhiteSpace(cookieToken)
        )
        {
            return false;
        }

        if (!request.Headers.TryGetValue(HeaderName, out var headerToken))
        {
            return false;
        }

        var provided = headerToken.ToString();
        return provided.Length == cookieToken.Length
            && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(provided),
                Encoding.UTF8.GetBytes(cookieToken)
            );
    }
}

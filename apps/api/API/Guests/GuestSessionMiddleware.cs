using Application.Guests.Core;
using Application.Guests.Queries;

namespace API.Guests;

public sealed class GuestSessionMiddleware
{
    private readonly RequestDelegate _next;

    public GuestSessionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var rawToken = GuestSessionCookie.Read(context.Request);
        GuestSessionContext.SetToken(context, rawToken);

        if (!string.IsNullOrWhiteSpace(rawToken))
        {
            var getCurrent = context.RequestServices.GetRequiredService<GetCurrent>();
            try
            {
                var profile = await getCurrent.ExecuteAsync(rawToken, context.RequestAborted);
                GuestSessionContext.SetProfile(context, profile);
            }
            catch (GuestSessionInactiveException)
            {
                // Leave the request unresolved so create-session can issue a new cookie.
            }
        }

        await _next(context);
    }
}

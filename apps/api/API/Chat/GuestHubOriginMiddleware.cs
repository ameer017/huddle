namespace API.Chat;

public sealed class GuestHubOriginMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string? _webOrigin;

    public GuestHubOriginMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        _webOrigin = configuration["WEB_BASE_URL"] ?? configuration["Web:Origin"];
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (
            context.Request.Path.StartsWithSegments("/hubs")
            && !string.IsNullOrWhiteSpace(_webOrigin)
        )
        {
            var origin = context.Request.Headers.Origin.ToString();
            if (
                string.IsNullOrWhiteSpace(origin)
                || !string.Equals(origin, _webOrigin, StringComparison.OrdinalIgnoreCase)
            )
            {
                await Results
                    .Problem(
                        title: "Origin is not allowed.",
                        statusCode: StatusCodes.Status403Forbidden
                    )
                    .ExecuteAsync(context);
                return;
            }
        }

        await _next(context);
    }
}

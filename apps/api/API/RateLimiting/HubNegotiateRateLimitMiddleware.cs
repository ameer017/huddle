namespace API.RateLimiting;

public sealed class HubNegotiateRateLimitMiddleware
{
    private readonly RequestDelegate _next;

    public HubNegotiateRateLimitMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ApiRateLimitStore store)
    {
        if (IsNegotiate(context.Request))
        {
            var acquired = await store.TryAcquireAsync(
                ApiRateLimiting.HubConnectPolicy,
                context,
                context.RequestAborted
            );
            if (!acquired)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await Results
                    .Problem(
                        title: "Too many requests.",
                        statusCode: StatusCodes.Status429TooManyRequests
                    )
                    .ExecuteAsync(context);
                return;
            }
        }

        await _next(context);
    }

    private static bool IsNegotiate(HttpRequest request) =>
        HttpMethods.IsPost(request.Method)
        && request.Path.StartsWithSegments("/hubs")
        && request.Path.Value?.EndsWith("/negotiate", StringComparison.OrdinalIgnoreCase) == true;
}

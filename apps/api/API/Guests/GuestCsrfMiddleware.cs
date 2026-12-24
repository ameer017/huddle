namespace API.Guests;

public sealed class GuestCsrfMiddleware
{
    private readonly RequestDelegate _next;

    public GuestCsrfMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (RequiresValidation(context.Request) && !GuestCsrf.IsValid(context.Request))
        {
            await Results
                .Problem(
                    title: "CSRF token is missing or invalid.",
                    statusCode: StatusCodes.Status400BadRequest
                )
                .ExecuteAsync(context);
            return;
        }

        await _next(context);
    }

    private static bool RequiresValidation(HttpRequest request)
    {
        if (
            HttpMethods.IsGet(request.Method)
            || HttpMethods.IsHead(request.Method)
            || HttpMethods.IsOptions(request.Method)
        )
        {
            return false;
        }

        return request.Path.StartsWithSegments("/api") || request.Path.StartsWithSegments("/hubs");
    }
}

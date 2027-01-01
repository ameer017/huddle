namespace API.Guests;

public sealed class GuestSecurityHeadersMiddleware
{
    public const string ProductionContentSecurityPolicy =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    // Swagger UI is HTML and needs its own scripts and styles. JSON responses still send nosniff.
    public const string DevelopmentContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    private readonly RequestDelegate _next;
    private readonly IHostEnvironment _environment;

    public GuestSecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
    {
        _next = next;
        _environment = environment;
    }

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            headers["X-Frame-Options"] = "DENY";
            headers["Cache-Control"] = "no-store";
            headers["Content-Security-Policy"] = _environment.IsDevelopment()
                ? DevelopmentContentSecurityPolicy
                : ProductionContentSecurityPolicy;
            return Task.CompletedTask;
        });

        return _next(context);
    }
}

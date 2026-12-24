using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Guests;

public static class GuestRateLimiting
{
    public const string CreatePolicy = "guest-create";
    public const string WritePolicy = "guest-write";
    public const string CsrfPolicy = "guest-csrf";

    public static IServiceCollection AddGuestRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var createLimit = ReadLimit(configuration, "RateLimiting:GuestCreatePermitLimit", 10);
        var writeLimit = ReadLimit(configuration, "RateLimiting:GuestWritePermitLimit", 30);
        var csrfLimit = ReadLimit(configuration, "RateLimiting:GuestCsrfPermitLimit", 30);
        var windowSeconds = ReadLimit(configuration, "RateLimiting:WindowSeconds", 60);
        var window = TimeSpan.FromSeconds(windowSeconds);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await Results
                    .Problem(title: "Too many requests.", statusCode: StatusCodes.Status429TooManyRequests)
                    .ExecuteAsync(context.HttpContext);
            };
            options.AddPolicy(CreatePolicy, context => CreatePartition(context, createLimit, window));
            options.AddPolicy(WritePolicy, context => CreatePartition(context, writeLimit, window));
            options.AddPolicy(CsrfPolicy, context => CreatePartition(context, csrfLimit, window));
        });

        return services;
    }

    private static RateLimitPartition<string> CreatePartition(
        HttpContext context,
        int permitLimit,
        TimeSpan window
    )
    {
        var key = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = window,
                QueueLimit = 0,
                AutoReplenishment = true,
            }
        );
    }

    private static int ReadLimit(IConfiguration configuration, string key, int fallback)
    {
        return int.TryParse(configuration[key], out var value) && value > 0 ? value : fallback;
    }
}

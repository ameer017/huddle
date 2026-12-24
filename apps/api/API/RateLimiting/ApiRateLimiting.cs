using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace API.RateLimiting;

public static class ApiRateLimiting
{
    public const string GuestCreatePolicy = "guest-create";
    public const string GuestWritePolicy = "guest-write";
    public const string GuestCsrfPolicy = "guest-csrf";
    public const string RoomWritePolicy = "room-write";
    public const string RoomJoinPolicy = "room-join";

    public static IServiceCollection AddApiRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var guestCreateLimit = ReadLimit(configuration, "RateLimiting:GuestCreatePermitLimit", 10);
        var guestWriteLimit = ReadLimit(configuration, "RateLimiting:GuestWritePermitLimit", 30);
        var guestCsrfLimit = ReadLimit(configuration, "RateLimiting:GuestCsrfPermitLimit", 30);
        var roomWriteLimit = ReadLimit(configuration, "RateLimiting:RoomWritePermitLimit", 30);
        var roomJoinLimit = ReadLimit(configuration, "RateLimiting:RoomJoinPermitLimit", 30);
        var windowSeconds = ReadLimit(configuration, "RateLimiting:WindowSeconds", 60);
        var window = TimeSpan.FromSeconds(windowSeconds);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await Results
                    .Problem(
                        title: "Too many requests.",
                        statusCode: StatusCodes.Status429TooManyRequests
                    )
                    .ExecuteAsync(context.HttpContext);
            };
            options.AddPolicy(
                GuestCreatePolicy,
                context => CreateIpPartition(context, guestCreateLimit, window)
            );
            options.AddPolicy(
                GuestWritePolicy,
                context => CreateIpPartition(context, guestWriteLimit, window)
            );
            options.AddPolicy(
                GuestCsrfPolicy,
                context => CreateIpPartition(context, guestCsrfLimit, window)
            );
            options.AddPolicy(
                RoomWritePolicy,
                context => CreateIpPartition(context, roomWriteLimit, window)
            );
            options.AddPolicy(
                RoomJoinPolicy,
                context => CreateIpPartition(context, roomJoinLimit, window)
            );
        });

        return services;
    }

    private static RateLimitPartition<string> CreateIpPartition(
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

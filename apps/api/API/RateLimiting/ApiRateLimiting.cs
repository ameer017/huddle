using Domain.Moderation;
using Microsoft.AspNetCore.RateLimiting;

namespace API.RateLimiting;

public static class ApiRateLimiting
{
    public const string GuestCreatePolicy = "guest-create";
    public const string GuestWritePolicy = "guest-write";
    public const string GuestCsrfPolicy = "guest-csrf";
    public const string RoomWritePolicy = "room-write";
    public const string RoomJoinPolicy = "room-join";
    public const string ChatSendPolicy = "chat-send";
    public const string ChatTypingPolicy = "chat-typing";
    public const string HubConnectPolicy = "hub-connect";
    public const string MatchmakingPolicy = "matchmaking";
    public const string ActivityPolicy = "activity";
    public const string ReportPolicy = "report";
    public const string ModerationPolicy = "moderation";

    public static IServiceCollection AddApiRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var window = TimeSpan.FromSeconds(ReadLimit(configuration, "RateLimiting:WindowSeconds", 60));
        services.AddSingleton(provider =>
            new ApiRateLimitStore(
                provider.GetRequiredService<IRateLimitCounter>(),
                PermitLimits(configuration),
                window
            )
        );
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, _) =>
            {
                var path = context.HttpContext.Request.Path;
                if (path.StartsWithSegments("/api/reports"))
                {
                    await context
                        .HttpContext.RequestServices.GetRequiredService<ApiRateLimitStore>()
                        .MarkFloodedAsync(context.HttpContext);
                }

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await Results
                    .Problem(
                        title: "Too many requests.",
                        statusCode: StatusCodes.Status429TooManyRequests
                    )
                    .ExecuteAsync(context.HttpContext);
            };
            AddPolicy(options, GuestCreatePolicy);
            AddPolicy(options, GuestWritePolicy);
            AddPolicy(options, GuestCsrfPolicy);
            AddPolicy(options, RoomWritePolicy);
            AddPolicy(options, RoomJoinPolicy);
            AddPolicy(options, ChatSendPolicy);
            AddPolicy(options, ChatTypingPolicy);
            AddPolicy(options, HubConnectPolicy);
            AddPolicy(options, MatchmakingPolicy);
            AddPolicy(options, ActivityPolicy);
            AddPolicy(options, ReportPolicy);
            AddPolicy(options, ModerationPolicy);
        });

        return services;
    }

    private static void AddPolicy(RateLimiterOptions options, string policy)
    {
        options.AddPolicy(
            policy,
            context =>
                context.RequestServices.GetRequiredService<ApiRateLimitStore>()
                    .GetHttpPartition(policy, context)
        );
    }

    private static Dictionary<string, int> PermitLimits(IConfiguration configuration) =>
        new()
        {
            [GuestCreatePolicy] = ReadLimit(configuration, "RateLimiting:GuestCreatePermitLimit", 10),
            [GuestWritePolicy] = ReadLimit(configuration, "RateLimiting:GuestWritePermitLimit", 30),
            [GuestCsrfPolicy] = ReadLimit(configuration, "RateLimiting:GuestCsrfPermitLimit", 30),
            [RoomWritePolicy] = ReadLimit(configuration, "RateLimiting:RoomWritePermitLimit", 30),
            [RoomJoinPolicy] = ReadLimit(configuration, "RateLimiting:RoomJoinPermitLimit", 30),
            [ChatSendPolicy] = ReadLimit(configuration, "RateLimiting:ChatSendPermitLimit", 30),
            [ChatTypingPolicy] = ReadLimit(configuration, "RateLimiting:ChatTypingPermitLimit", 60),
            [HubConnectPolicy] = ReadLimit(configuration, "RateLimiting:HubConnectPermitLimit", 30),
            [MatchmakingPolicy] = ReadLimit(configuration, "RateLimiting:MatchmakingPermitLimit", 30),
            [ActivityPolicy] = ReadLimit(configuration, "RateLimiting:ActivityPermitLimit", 30),
            [ReportPolicy] = ReadLimit(configuration, "RateLimiting:ReportPermitLimit", 10),
            [ModerationPolicy] = ReadLimit(configuration, "RateLimiting:ModerationPermitLimit", 30),
        };

    private static int ReadLimit(IConfiguration configuration, string key, int fallback)
    {
        return int.TryParse(configuration[key], out var value) && value > 0 ? value : fallback;
    }
}

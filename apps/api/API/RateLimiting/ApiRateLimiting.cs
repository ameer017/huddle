using System.Threading.RateLimiting;
using Domain.RateLimiting;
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

    public static IServiceCollection AddApiRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var window = TimeSpan.FromSeconds(ReadLimit(configuration, "RateLimiting:WindowSeconds", 60));
        var permitLimits = new Dictionary<string, int>
        {
            [GuestCreatePolicy] = ReadLimit(
                configuration,
                "RateLimiting:GuestCreatePermitLimit",
                10
            ),
            [GuestWritePolicy] = ReadLimit(
                configuration,
                "RateLimiting:GuestWritePermitLimit",
                30
            ),
            [GuestCsrfPolicy] = ReadLimit(configuration, "RateLimiting:GuestCsrfPermitLimit", 30),
            [RoomWritePolicy] = ReadLimit(configuration, "RateLimiting:RoomWritePermitLimit", 30),
            [RoomJoinPolicy] = ReadLimit(configuration, "RateLimiting:RoomJoinPermitLimit", 30),
            [ChatSendPolicy] = ReadLimit(configuration, "RateLimiting:ChatSendPermitLimit", 30),
            [ChatTypingPolicy] = ReadLimit(
                configuration,
                "RateLimiting:ChatTypingPermitLimit",
                60
            ),
            [HubConnectPolicy] = ReadLimit(
                configuration,
                "RateLimiting:HubConnectPermitLimit",
                30
            ),
            [MatchmakingPolicy] = ReadLimit(
                configuration,
                "RateLimiting:MatchmakingPermitLimit",
                30
            ),
            [ActivityPolicy] = ReadLimit(
                configuration,
                "RateLimiting:ActivityPermitLimit",
                30
            ),
        };

        services.AddSingleton(provider => new ApiRateLimitStore(
            permitLimits,
            window,
            provider.GetRequiredService<IRateLimitCounter>()
        ));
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
                context => GetPartition(GuestCreatePolicy, context)
            );
            options.AddPolicy(
                GuestWritePolicy,
                context => GetPartition(GuestWritePolicy, context)
            );
            options.AddPolicy(
                GuestCsrfPolicy,
                context => GetPartition(GuestCsrfPolicy, context)
            );
            options.AddPolicy(
                RoomWritePolicy,
                context => GetPartition(RoomWritePolicy, context)
            );
            options.AddPolicy(
                RoomJoinPolicy,
                context => GetPartition(RoomJoinPolicy, context)
            );
            options.AddPolicy(
                ChatSendPolicy,
                context => GetPartition(ChatSendPolicy, context)
            );
            options.AddPolicy(
                ChatTypingPolicy,
                context => GetPartition(ChatTypingPolicy, context)
            );
            options.AddPolicy(
                HubConnectPolicy,
                context => GetPartition(HubConnectPolicy, context)
            );
            options.AddPolicy(
                MatchmakingPolicy,
                context => GetPartition(MatchmakingPolicy, context)
            );
            options.AddPolicy(
                ActivityPolicy,
                context => GetPartition(ActivityPolicy, context)
            );
        });

        return services;
    }

    private static RateLimitPartition<string> GetPartition(string policy, HttpContext context) =>
        context
            .RequestServices.GetRequiredService<ApiRateLimitStore>()
            .GetHttpPartition(policy, context);

    private static int ReadLimit(IConfiguration configuration, string key, int fallback)
    {
        return int.TryParse(configuration[key], out var value) && value > 0 ? value : fallback;
    }
}

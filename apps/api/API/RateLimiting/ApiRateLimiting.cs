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
        var store = new ApiRateLimitStore(
            new Dictionary<string, int>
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
            },
            window
        );

        services.AddSingleton(store);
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
                context => store.GetHttpPartition(GuestCreatePolicy, context)
            );
            options.AddPolicy(
                GuestWritePolicy,
                context => store.GetHttpPartition(GuestWritePolicy, context)
            );
            options.AddPolicy(
                GuestCsrfPolicy,
                context => store.GetHttpPartition(GuestCsrfPolicy, context)
            );
            options.AddPolicy(
                RoomWritePolicy,
                context => store.GetHttpPartition(RoomWritePolicy, context)
            );
            options.AddPolicy(
                RoomJoinPolicy,
                context => store.GetHttpPartition(RoomJoinPolicy, context)
            );
            options.AddPolicy(
                ChatSendPolicy,
                context => store.GetHttpPartition(ChatSendPolicy, context)
            );
            options.AddPolicy(
                ChatTypingPolicy,
                context => store.GetHttpPartition(ChatTypingPolicy, context)
            );
            options.AddPolicy(
                HubConnectPolicy,
                context => store.GetHttpPartition(HubConnectPolicy, context)
            );
            options.AddPolicy(
                MatchmakingPolicy,
                context => store.GetHttpPartition(MatchmakingPolicy, context)
            );
            options.AddPolicy(
                ActivityPolicy,
                context => store.GetHttpPartition(ActivityPolicy, context)
            );
        });

        return services;
    }

    private static int ReadLimit(IConfiguration configuration, string key, int fallback)
    {
        return int.TryParse(configuration[key], out var value) && value > 0 ? value : fallback;
    }
}

using Microsoft.AspNetCore.SignalR;

namespace API.RateLimiting;

public sealed class RoomHubRateLimitFilter : IHubFilter
{
    private readonly ApiRateLimitStore _store;

    public RoomHubRateLimitFilter(ApiRateLimitStore store)
    {
        _store = store;
    }

    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next
    )
    {
        var policy = invocationContext.HubMethodName switch
        {
            "JoinRoom" or "GetSnapshot" or "LeaveRoom" => ApiRateLimiting.RoomJoinPolicy,
            "SendMessage" => ApiRateLimiting.ChatSendPolicy,
            "StartTyping" or "StopTyping" => ApiRateLimiting.ChatTypingPolicy,
            "Start" or "Submit" => ApiRateLimiting.ActivityPolicy,
            "JoinActivity" => ApiRateLimiting.RoomJoinPolicy,
            _ => ApiRateLimiting.HubConnectPolicy,
        };

        var acquired = await _store.TryAcquireAsync(
            policy,
            invocationContext.Context.GetHttpContext(),
            invocationContext.Context.ConnectionAborted
        );
        if (!acquired)
        {
            throw new HubException("Too many requests.");
        }

        return await next(invocationContext);
    }
}

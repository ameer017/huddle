using System.Threading.RateLimiting;
using Domain.Moderation;

namespace API.RateLimiting;

public sealed class ApiRateLimitStore
{
    private readonly IRateLimitCounter _counter;
    private readonly IReadOnlyDictionary<string, int> _permitLimits;
    private readonly TimeSpan _window;

    public ApiRateLimitStore(
        IRateLimitCounter counter,
        IReadOnlyDictionary<string, int> permitLimits,
        TimeSpan window
    )
    {
        _counter = counter;
        _permitLimits = permitLimits;
        _window = window;
    }

    public RateLimitPartition<string> GetHttpPartition(string policy, HttpContext context)
    {
        var key = PartitionKey(policy, context);
        return RateLimitPartition.Get(
            key,
            partitionKey =>
                new RedisFixedWindowRateLimiter(
                    _counter,
                    partitionKey,
                    RequireLimit(policy),
                    _window
                )
        );
    }

    public async ValueTask<bool> TryAcquireAsync(
        string policy,
        HttpContext? context,
        CancellationToken cancellationToken = default
    )
    {
        if (await IsFloodedAsync(context, cancellationToken) && IsFloodSensitive(policy))
        {
            return false;
        }

        try
        {
            var current = await _counter.IncrementAsync(
                PartitionKey(policy, context),
                _window,
                cancellationToken
            );
            if (current <= RequireLimit(policy))
            {
                return true;
            }
        }
        catch (Exception)
        {
            return false;
        }

        if (IsFloodSensitive(policy))
        {
            await MarkFloodedCoreAsync(context, cancellationToken);
        }

        return false;
    }

    public Task MarkFloodedAsync(
        HttpContext? context,
        CancellationToken cancellationToken = default
    ) => MarkFloodedCoreAsync(context, cancellationToken);

    public async Task<bool> IsFloodedAsync(
        HttpContext? context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            return await _counter.ExistsAsync(FloodKey(context), cancellationToken);
        }
        catch (Exception)
        {
            return true;
        }
    }

    public static string ClientKey(HttpContext? context) =>
        context?.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private async Task MarkFloodedCoreAsync(HttpContext? context, CancellationToken cancellationToken)
    {
        try
        {
            await _counter.SetAsync(
                FloodKey(context),
                ModerationLimits.FloodBlock,
                cancellationToken
            );
        }
        catch (Exception)
        {
        }
    }

    private string PartitionKey(string policy, HttpContext? context) =>
        $"{policy}:{ClientKey(context)}";

    private static string FloodKey(HttpContext? context) => $"flood:{ClientKey(context)}";

    private int RequireLimit(string policy)
    {
        if (_permitLimits.TryGetValue(policy, out var limit))
        {
            return limit;
        }

        throw new InvalidOperationException($"Rate limit policy '{policy}' is not registered.");
    }

    private static bool IsFloodSensitive(string policy) =>
        policy is ApiRateLimiting.ChatSendPolicy or ApiRateLimiting.ReportPolicy;
}

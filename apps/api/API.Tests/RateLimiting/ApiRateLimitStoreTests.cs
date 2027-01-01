using System.Net;
using API.Configuration;
using API.RateLimiting;
using Domain.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Persistence.RateLimiting;
using StackExchange.Redis;

namespace API.Tests.RateLimiting;

public sealed class ApiRateLimitStoreTests : IAsyncLifetime
{
    private const string Policy = "test-policy";

    private readonly string _prefix = $"rl{Guid.NewGuid():N}";
    private readonly List<IConnectionMultiplexer> _connections = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var connection in _connections)
        {
            await connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Two_api_instances_share_one_limit_through_redis()
    {
        using var first = CreateStore(await ConnectAsync(), permitLimit: 2);
        using var second = CreateStore(await ConnectAsync(), permitLimit: 2);
        var client = Client("203.0.113.7");

        Assert.True(await first.TryAcquireAsync(Policy, client));
        Assert.True(await second.TryAcquireAsync(Policy, client));
        Assert.False(await first.TryAcquireAsync(Policy, client));
        Assert.False(await second.TryAcquireAsync(Policy, client));
    }

    [Fact]
    public async Task Concurrent_requests_on_two_instances_cannot_exceed_the_limit()
    {
        using var first = CreateStore(await ConnectAsync(), permitLimit: 5);
        using var second = CreateStore(await ConnectAsync(), permitLimit: 5);
        var client = Client("203.0.113.7");

        var results = await Task.WhenAll(
            Enumerable
                .Range(0, 40)
                .Select(index =>
                    (index % 2 == 0 ? first : second).TryAcquireAsync(Policy, client).AsTask()
                )
        );

        Assert.Equal(5, results.Count(acquired => acquired));
    }

    [Fact]
    public async Task Each_client_has_its_own_limit()
    {
        using var store = CreateStore(await ConnectAsync(), permitLimit: 1);

        Assert.True(await store.TryAcquireAsync(Policy, Client("203.0.113.7")));
        Assert.True(await store.TryAcquireAsync(Policy, Client("203.0.113.8")));
        Assert.False(await store.TryAcquireAsync(Policy, Client("203.0.113.7")));
    }

    [Fact]
    public async Task Limit_resets_when_the_window_ends()
    {
        var window = TimeSpan.FromMilliseconds(500);
        using var store = CreateStore(await ConnectAsync(), permitLimit: 1, window);
        var client = Client("203.0.113.7");
        Assert.True(await store.TryAcquireAsync(Policy, client));
        Assert.False(await store.TryAcquireAsync(Policy, client));

        await Task.Delay(window * 2);

        Assert.True(await store.TryAcquireAsync(Policy, client));
    }

    [Fact]
    public async Task Limit_still_applies_per_instance_when_redis_is_unavailable()
    {
        var redis = await ConnectionMultiplexer.ConnectAsync(
            "localhost:1,abortConnect=false,connectTimeout=200"
        );
        _connections.Add(redis);
        using var store = CreateStore(redis, permitLimit: 1);
        var client = Client("203.0.113.7");

        Assert.True(await store.TryAcquireAsync(Policy, client));
        Assert.False(await store.TryAcquireAsync(Policy, client));
    }

    private ApiRateLimitStore CreateStore(
        IConnectionMultiplexer redis,
        int permitLimit,
        TimeSpan? window = null
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["RateLimiting:RedisPrefix"] = _prefix }
            )
            .Build();
        IRateLimitCounter counter = new RedisRateLimitCounter(
            redis,
            configuration,
            NullLogger<RedisRateLimitCounter>.Instance
        );
        return new ApiRateLimitStore(
            new Dictionary<string, int> { [Policy] = permitLimit },
            window ?? TimeSpan.FromMinutes(1),
            counter
        );
    }

    private async Task<IConnectionMultiplexer> ConnectAsync()
    {
        LocalEnvironment.Load();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Redis");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var redis = await ConnectionMultiplexer.ConnectAsync(connectionString);
        _connections.Add(redis);
        return redis;
    }

    private static HttpContext Client(string address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(address);
        return context;
    }
}

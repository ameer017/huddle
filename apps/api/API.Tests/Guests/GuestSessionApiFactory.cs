using Application.Activities.Core;
using Domain.Activities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace API.Tests.Guests;

public sealed class GuestSessionApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _databasePath = Path.Combine(
        Path.GetTempPath(),
        $"huddle-api-{Guid.NewGuid():N}.db"
    );
    private readonly string _redisPrefix = $"mm{Guid.NewGuid():N}";

    public AdjustableTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public int CreatePermitLimit { get; init; } = 10_000;
    public int WritePermitLimit { get; init; } = 10_000;
    public int CsrfPermitLimit { get; init; } = 10_000;
    public int RoomWritePermitLimit { get; init; } = 10_000;
    public int RoomJoinPermitLimit { get; init; } = 10_000;
    public int ChatSendPermitLimit { get; init; } = 10_000;
    public int ChatTypingPermitLimit { get; init; } = 10_000;
    public int HubConnectPermitLimit { get; init; } = 10_000;
    public int MatchmakingPermitLimit { get; init; } = 10_000;
    public int ActivityPermitLimit { get; init; } = 10_000;
    public int SmallerGroupWaitSeconds { get; init; } = 0;
    public int DisconnectGraceSeconds { get; init; } = 5;
    public int AcceptWindowSeconds { get; init; } = 30;
    public int WorkerIntervalMs { get; init; } = 200;
    public string? RedisConnectionString { get; init; }
    public string EnvironmentName { get; init; } = "Development";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={_databasePath}");
        if (!string.IsNullOrWhiteSpace(RedisConnectionString))
        {
            builder.UseSetting("ConnectionStrings:Redis", RedisConnectionString);
        }
        builder.UseSetting("RateLimiting:GuestCreatePermitLimit", CreatePermitLimit.ToString());
        builder.UseSetting("RateLimiting:GuestWritePermitLimit", WritePermitLimit.ToString());
        builder.UseSetting("RateLimiting:GuestCsrfPermitLimit", CsrfPermitLimit.ToString());
        builder.UseSetting("RateLimiting:RoomWritePermitLimit", RoomWritePermitLimit.ToString());
        builder.UseSetting("RateLimiting:RoomJoinPermitLimit", RoomJoinPermitLimit.ToString());
        builder.UseSetting("RateLimiting:ChatSendPermitLimit", ChatSendPermitLimit.ToString());
        builder.UseSetting("RateLimiting:ChatTypingPermitLimit", ChatTypingPermitLimit.ToString());
        builder.UseSetting("RateLimiting:HubConnectPermitLimit", HubConnectPermitLimit.ToString());
        builder.UseSetting(
            "RateLimiting:MatchmakingPermitLimit",
            MatchmakingPermitLimit.ToString()
        );
        builder.UseSetting("RateLimiting:ActivityPermitLimit", ActivityPermitLimit.ToString());
        builder.UseSetting("Activities:WorkerEnabled", "false");
        builder.UseSetting("Activities:WorkerIntervalMs", "200");
        builder.UseSetting("Activities:ImpostorRolesSeconds", "30");
        builder.UseSetting("RateLimiting:WindowSeconds", "60");
        builder.UseSetting("RateLimiting:RedisPrefix", $"rl{_redisPrefix}");
        builder.UseSetting("Matchmaking:SmallerGroupWaitSeconds", SmallerGroupWaitSeconds.ToString());
        builder.UseSetting("Matchmaking:DisconnectGraceSeconds", DisconnectGraceSeconds.ToString());
        builder.UseSetting("Matchmaking:AcceptWindowSeconds", AcceptWindowSeconds.ToString());
        builder.UseSetting("Matchmaking:WorkerIntervalMs", WorkerIntervalMs.ToString());
        builder.UseSetting("Matchmaking:WorkerEnabled", "true");
        builder.UseSetting("Matchmaking:RedisPrefix", _redisPrefix);
        builder.UseSetting("Presence:RedisPrefix", $"pr{_redisPrefix}");
        builder.UseSetting("Web:Origin", "http://localhost:3000");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IWouldYouRatherSource>();
            services.AddSingleton<IWouldYouRatherSource, CatalogWouldYouRatherSource>();
            services.RemoveAll<ITriviaSource>();
            services.AddSingleton<ITriviaSource, CatalogTriviaSource>();
        });
    }

    public new HttpClient CreateClient()
    {
        return base.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = true,
            }
        );
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        foreach (
            var path in new[] { _databasePath, $"{_databasePath}-shm", $"{_databasePath}-wal" }
        )
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}

internal sealed class CatalogWouldYouRatherSource : IWouldYouRatherSource
{
    public Task<IReadOnlyList<WouldYouRatherPrompt>> DealAsync(
        int count,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(WouldYouRatherCatalog.Deal(count, new Random(7)));
}

internal sealed class CatalogTriviaSource : ITriviaSource
{
    public Task<IReadOnlyList<TriviaCategory>> ListCategoriesAsync(
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<TriviaCategory>>(
            [new TriviaCategory(17, "Science & Nature"), new TriviaCategory(22, "Geography")]
        );

    public Task<IReadOnlyList<TriviaQuestion>> DealAsync(
        int count,
        int? categoryId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(TriviaCatalog.Deal(count, new Random(7)));
}

public sealed class AdjustableTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public AdjustableTimeProvider(DateTimeOffset utcNow)
    {
        _utcNow = utcNow;
    }

    public void Advance(TimeSpan duration)
    {
        _utcNow += duration;
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;
}
